# SmartTransit

[![CI](https://github.com/reinansilveira/SmartTransit/actions/workflows/ci.yml/badge.svg?branch=master)](https://github.com/reinansilveira/SmartTransit/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10_LTS-512BD4)
![PostGIS](https://img.shields.io/badge/PostgreSQL-PostGIS-336791)
![Redis](https://img.shields.io/badge/Redis-7-DC382D)

API de rastreamento de ônibus em tempo real: recebe as posições de GPS da frota, mostra os veículos se movendo no mapa, encontra as paradas próximas e calcula a previsão de chegada (ETA) em cada parada. Linhas e paradas podem ser importadas de qualquer feed **GTFS**, o formato aberto que as agências de transporte publicam.

No modo [Belo Horizonte ao vivo](#belo-horizonte-ao-vivo-gtfs-realtime), a API acompanha os **~1.700 ônibus reais da cidade** a partir do feed GTFS-Realtime oficial da prefeitura.

**Demo online:** [smarttransit-t4pc.onrender.com](https://smarttransit-t4pc.onrender.com) (mapa ao vivo de Aracaju) · [documentação da API](https://smarttransit-t4pc.onrender.com/docs). Roda no plano gratuito do Render com banco no Neon: depois de 15 minutos sem acesso a API dorme, e o primeiro acesso leva cerca de 1 minuto para acordar.

![Mapa ao vivo de Aracaju com as paradas reais do OpenStreetMap, as linhas de exemplo e a previsão de chegada na parada selecionada](docs/mapa-ao-vivo.jpg)

## Destaques

| | O que faz | Como |
|---|---|---|
| **Ônibus reais** | ~1.700 ônibus de Belo Horizonte no mapa e na previsão de chegada | Leitura do feed GTFS-Realtime (protobuf) a cada 30 s, cadastro automático dos veículos e ligação com as linhas do GTFS |
| **Tempo real** | Posições chegam ao mapa poucos milissegundos depois de o lote fechar (no máximo 250 ms) | SignalR com grupos por linha; backplane Redis para várias instâncias |
| **Alto volume de escrita** | ~12 mil req/s de posições individuais, ~40 mil posições/s em lote ([medido](#teste-de-carga)) | A requisição só valida e enfileira (`Channel`); um `BackgroundService` grava em lote com `COPY` binário do PostgreSQL |
| **Consultas geográficas** | "Quais paradas ficam a 500 m de mim?" | Coluna `geography` calculada no PostGIS + índice GiST + `ST_DWithin` |
| **Última posição em cache** | Posição atual e "ônibus perto de mim" sem tocar no banco | Redis: hash + `GEOSEARCH`, atualizados por um script Lua atômico que descarta leituras fora de ordem |
| **Previsão de chegada** | Minutos até o ônibus chegar e quantas paradas faltam | Projeção do veículo no itinerário + velocidade média da linha nos últimos 15 min |
| **GTFS** | Importa o feed real de Belo Horizonte (9,9 mil paradas, 6,7 milhões de horários) em 18 s ([medido](#dados-reais)) | Leitor CSV em streaming, em duas passadas; reimportar atualiza pelo id do GTFS, sem duplicar |
| **Segurança** | Papéis Admin, Tracker (equipamento) e Passageiro | JWT + refresh token com rotação e detecção de reuso; senhas com BCrypt; rate limiting |

## Arquitetura

Clean Architecture em quatro projetos. As regras de negócio ficam nas entidades do domínio, que não conhecem banco nem HTTP.

```
src/
  SmartTransit.Domain          Entidades e regras: Line, Stop, Vehicle, VehiclePosition, EtaCalculator
  SmartTransit.Application     Casos de uso, DTOs, portas (interfaces), fila de ingestão, importador GTFS
  SmartTransit.Infrastructure  EF Core + PostGIS, Redis, COPY binário, JWT, BCrypt, gravador em lote
  SmartTransit.Api             Minimal APIs, SignalR, OpenAPI, health checks, simulador de frota, mapa
tests/
  SmartTransit.UnitTests         Domínio e casos de uso com fakes
  SmartTransit.IntegrationTests  API real contra PostGIS e Redis em containers (Testcontainers)
  fixtures/gtfs-minimo/          Feed GTFS pequeno e controlado, usado pelos testes
samples/gtfs/aracaju/           Feed de demonstração: paradas reais de Aracaju (OpenStreetMap)
tools/osm-gtfs/                 Script que gera o feed de Aracaju a partir do OpenStreetMap
loadtest/                       Script k6
```

### Caminho de uma posição de GPS

```mermaid
flowchart LR
    GPS[Equipamento no ônibus] -- "POST /api/positions" --> API
    API -- valida e enfileira<br/>responde 202 --> Q[(Channel<br/>fila em memória)]
    Q --> W[PositionWriterService<br/>lotes de até 1000 ou 250 ms]
    W -- "script Lua<br/>só se for mais nova" --> R[(Redis<br/>última posição + índice geo)]
    W -- COPY binário --> P[(PostgreSQL<br/>histórico)]
    W -- só as aceitas --> H[SignalR Hub]
    H -- "grupo line:{id}" --> M[Mapa / app]
```

Decisões e por quê:

- **A requisição não espera o banco.** Validar, consultar o veículo (em cache) e enfileirar leva menos de 1 ms. Se a fila enche, a API responde `503` com `Retry-After` em vez de travar: é o backpressure para o equipamento reenviar depois.
- **COPY binário em vez de INSERT.** Para milhares de linhas por segundo, `COPY` é ordens de grandeza mais rápido que `SaveChanges`. O histórico é uma tabela append-only, sem FK para `vehicles`, para não pagar uma checagem por linha.
- **Redis para o "agora", PostgreSQL para o histórico.** A posição atual é lida o tempo todo e só importa a mais recente; o histórico é escrito o tempo todo e lido raramente.
- **Leituras fora de ordem.** GPS em rede móvel reenvia pacotes atrasados. O script Lua compara o horário da leitura com o guardado e ignora a mais velha, de forma atômica. O histórico guarda todas.
- **Domínio sem dependência de PostGIS.** `Stop` guarda latitude e longitude; a coluna `geography` é calculada pelo banco (`GENERATED ALWAYS AS ... STORED`) e só a infraestrutura a conhece.
- **Sem AutoMapper.** Mapeamento explícito nos DTOs: mais fácil de ler, de achar no "Find usages" e sem surpresa em tempo de execução.

### Previsão de chegada

O itinerário da linha é tratado como uma sequência de segmentos retos entre paradas. O veículo é projetado no segmento mais próximo (se estiver a mais de 400 m do trajeto, não há previsão). A distância restante é o resto do segmento atual mais os segmentos até a parada pedida, e o tempo usa a velocidade média dos ônibus da linha nos últimos 15 minutos. Sem histórico recente, vale a velocidade do próprio veículo e, por último, 20 km/h.

Limitação conhecida: o trajeto entre paradas é aproximado por uma reta. Usar o `shapes.txt` do GTFS (o desenho real da rua) é o próximo passo natural.

## Como rodar

Pré-requisitos: Docker. Para rodar fora do container, também o [.NET 10 SDK](https://dotnet.microsoft.com/download).

### Deploy

O [`render.yaml`](render.yaml) descreve o serviço no Render (Docker, plano gratuito). O banco é um PostgreSQL com PostGIS no Neon; a conexão entra pela variável `ConnectionStrings__Postgres` (o formato `postgresql://...` do Neon é aceito) e a chave JWT é gerada pelo próprio Render. Em produção não existe usuário administrador: a demo é só de leitura, com o simulador movendo os ônibus.

### Tudo em containers

```bash
docker compose --profile app up --build
```

Abra http://localhost:8080 para ver o mapa. Na primeira execução a API aplica as migrations, importa o feed de Aracaju, cria 3 ônibus por linha e liga o simulador, que move os ônibus pelo itinerário.

### API local, banco e Redis em containers

```bash
docker compose up -d
```

```bash
dotnet run --project src/SmartTransit.Api
```

A API sobe em http://localhost:5094. As portas do PostgreSQL (5433) e do Redis (6380) podem ser trocadas com as variáveis `POSTGRES_PORT` e `REDIS_PORT`.

| Endereço | O que é |
|---|---|
| `/` | Mapa ao vivo |
| `/docs` | Documentação interativa (Scalar, a partir do OpenAPI) |
| `/openapi/v1.json` | Especificação OpenAPI |
| `/health/ready` | Saúde do PostgreSQL e do Redis |

Para criar uma migration nova: `dotnet tool restore` e depois `dotnet ef migrations add Nome -p src/SmartTransit.Infrastructure -s src/SmartTransit.Infrastructure -o Persistence/Migrations`.

Usuário administrador de desenvolvimento: `admin@smarttransit.dev` / `Admin@12345` (definido em `appsettings.Development.json`; em produção o seed fica desligado e a chave JWT é obrigatória).

### Importar o GTFS de uma cidade

Com o `.zip` do feed em mãos:

```bash
TOKEN=$(curl -s -X POST localhost:5094/api/auth/login -H 'content-type: application/json' \
  -d '{"email":"admin@smarttransit.dev","password":"Admin@12345"}' | jq -r .accessToken)
curl -X POST localhost:5094/api/gtfs/import -H "Authorization: Bearer $TOKEN" -F "feed=@gtfs.zip"
```

Para cada linha, o importador usa a viagem de ida com mais paradas como itinerário. O banco guarda um feed por vez: cidades diferentes podem repetir ids no GTFS, então cada cidade deve ir para um banco próprio.

## Dados reais

### Aracaju (demonstração)

Aracaju não publica GTFS e o OpenStreetMap quase não tem as linhas urbanas da cidade. O feed em [`samples/gtfs/aracaju`](samples/gtfs/aracaju) combina:

- **Paradas reais:** os 423 pontos de ônibus mapeados no OpenStreetMap, com a posição real. Quem não tem nome no OSM recebe o da rua e da esquina mais próxima (ex.: "Av. Paulo Barreto de Menezes / R. Ecologista Chico Mendes").
- **Linhas fictícias:** 4 linhas que seguem avenidas reais (Beira Mar, Tancredo Neves, Hermes Fontes, corredor Norte) e só passam por paradas reais. O itinerário e os horários são inventados.

O feed é gerado pelo script [`tools/osm-gtfs/gerar_feed_aracaju.py`](tools/osm-gtfs/gerar_feed_aracaju.py), que consulta a Overpass API do OSM.

### Belo Horizonte (volume)

Para provar o importador com um feed oficial e grande, foi usado o GTFS da PBH/BHTrans (`GTFSBHTRANS.zip`, 53,7 MB, publicado em [dados.pbh.gov.br](https://dados.pbh.gov.br/dataset/gtfs) sob CC-BY). O arquivo não está no repositório: o modo BH ao vivo baixa sozinho, ou você pode baixar pelo portal e importar com o comando acima.

| Conteúdo do feed | |
|---|---|
| Paradas | 9.925 |
| Linhas | 326 |
| Viagens | 113.692 |
| Horários (`stop_times.txt`) | 6.691.004 linhas, 513 MB descompactado |

| Importação (mesma máquina do teste de carga) | Tempo | Pico de memória do processo |
|---|---|---|
| Primeira versão: todos os horários em memória | 14 s | ~990 MB |
| Versão atual: duas passadas no `stop_times.txt` | 18 s | ~365 MB |
| Reimportação (atualiza tudo, não duplica) | 12 s | ~365 MB |

Resultado: 9.877 paradas (as estações agrupadoras ficam de fora) e 326 linhas, sem nenhuma linha recusada. A busca de paradas a 500 m da Praça Sete responde em ~10 ms.

A primeira versão guardava os 6,7 milhões de horários para depois escolher a viagem de cada linha. A atual lê o arquivo duas vezes: na primeira só conta quantas paradas cada viagem tem e escolhe a viagem representativa; na segunda guarda apenas as paradas dessas 326 viagens. Fica um pouco mais lenta, mas cabe numa hospedagem com 512 MB de RAM.

## Belo Horizonte ao vivo (GTFS-Realtime)

![Ônibus reais de Belo Horizonte: linha 5401 selecionada e previsão de chegada na Av. Presidente Antônio Carlos](docs/bh-ao-vivo.jpg)

A PBH publica as posições da frota no padrão GTFS-Realtime ([dados.pbh.gov.br/dataset/gtfs-rt](https://dados.pbh.gov.br/dataset/gtfs-rt), CC-BY). Nesse modo:

1. Na primeira execução, a API baixa o GTFS estático de BH e importa as 9,9 mil paradas e 326 linhas.
2. A cada 30 s, um `BackgroundService` lê o feed de posições (protobuf, decodificado com o `.proto` oficial e `Google.Protobuf`).
3. Cada ônibus é cadastrado automaticamente pelo id do feed e ligado à linha pelo número (o feed de BH usa o número da linha, e não o `route_id`).
4. Leituras que não mudaram desde a consulta anterior são descartadas, para não duplicar o histórico.
5. As posições entram na **mesma fila** da ingestão por HTTP: Redis, SignalR, histórico e ETA funcionam sem nenhuma mudança.
6. O histórico é limpo automaticamente (24 h nesse modo; 7 dias por padrão).

Medido em 30/11/2026: **1.745 ônibus** na primeira leitura, todos ligados a uma linha e nenhum recusado. Nas leituras seguintes, ~1.400 posições novas a cada 30 s.

O mapa mostra a cidade inteira; buscar uma linha desenha o itinerário e destaca os ônibus dela. Clicar em qualquer ponto do mapa lista as paradas a até 400 m, e clicar numa parada mostra os próximos ônibus.

**Defasagem:** o próprio feed chega com as leituras de GPS 1 a 2 minutos atrasadas. Depois que a API recebe a posição, ela chega ao navegador em menos de 250 ms.

Para rodar, copie a URL "Posição de veículos" da página do dataset (ela inclui uma `accesskey` pública) e:

```bash
cp .env.example .env
```

Cole a URL em `BH_GTFS_RT_URL` no `.env` e suba o perfil `bh`:

```bash
docker compose --profile bh up --build
```

O mapa de BH abre em http://localhost:8081. Para rodar fora do container, exporte `GtfsRealtime__VehiclePositionsUrl` com a mesma URL e use `dotnet run --project src/SmartTransit.Api --launch-profile bh` (porta 5096). BH usa um banco e um database do Redis separados do Aracaju.

## Endpoints principais

| Método | Rota | Acesso | Descrição |
|---|---|---|---|
| `POST` | `/api/auth/register` · `/login` · `/refresh` · `/logout` | público | Cadastro de passageiro, login e rotação de tokens |
| `GET` | `/api/stops/nearby?lat=&lon=&radius=` | público | Paradas próximas, ordenadas por distância |
| `GET` | `/api/stops/{id}/arrivals` | público | Próximos ônibus e ETA |
| `GET` | `/api/lines/{id}` · `/api/lines/{id}/live` | público | Itinerário em ordem · posição atual da frota da linha |
| `GET` | `/api/vehicles/nearby?lat=&lon=&radius=` | público | Ônibus perto de um ponto, agora |
| `GET` | `/api/vehicles/live` | público | Última posição de toda a frota com sinal recente |
| `POST` | `/api/positions` · `/api/positions/batch` | Tracker, Admin | Ingestão de GPS (202 Accepted) |
| `GET` | `/api/vehicles/{id}/positions?from=&to=` | Admin | Histórico de posições |
| `POST/PUT/DELETE` | `/api/stops` · `/api/lines` · `/api/vehicles` | Admin | Cadastros |
| `POST` | `/api/gtfs/import` | Admin | Importação de feed GTFS |
| WS | `/hubs/tracking` | público | `SubscribeToLine(id)` / `SubscribeToFleet()` → evento `Positions` |

Erros seguem o padrão Problem Details (RFC 9457): `400` validação, `401`/`403` acesso, `404` não encontrado, `409` conflito (ex.: apagar parada que está em uma linha), `422` regra de negócio, `503` fila de ingestão cheia.

## Testes

```bash
dotnet test
```

- **83 testes unitários:** regras do domínio (itinerário, validação de GPS, cálculo de ETA, e-mail), rotação e reuso de refresh token, ingestão e backpressure, processamento em lote, previsão de chegada, leitor CSV, importação GTFS idempotente, feed de Aracaju, decodificação do GTFS-Realtime, ingestão do tempo real (cadastro automático, troca de linha, leituras repetidas, ids longos, prefixo em conflito, GPS sem sinal) e consulta única ao banco para requisições simultâneas do mesmo veículo.
- **25 testes de integração:** a API inteira contra PostGIS e Redis reais, sem mocks: consulta espacial, posição chegando ao Redis e ao histórico, mensagem recebida por um cliente SignalR, ETA de ponta a ponta, importação de GTFS por upload, ônibus do GTFS-Realtime aparecendo ao vivo, limpeza do histórico, fila cheia (503/`Retry-After`), rate limiting (o login conta no limite; Admin e Tracker não têm limite), autorização por papel e health check.

Os testes de integração precisam do Docker rodando (usam Testcontainers).

## Teste de carga

Script em [`loadtest/positions.js`](loadtest/positions.js), com [k6](https://k6.io). Cada execução cria 500 veículos, sobe a taxa durante 20 s e a mantém no pico por 40 s.

```bash
docker run --rm -i --network host -e MODE=single -e PEAK_RPS=12000 grafana/k6 run - < loadtest/positions.js
```

```bash
docker run --rm -i --network host -e MODE=batch -e PEAK_RPS=400 -e BATCH=100 grafana/k6 run - < loadtest/positions.js
```

Resultados em um notebook (AMD Ryzen 7 5700U, 8 núcleos/16 threads, 14 GB), com **API em Release, PostgreSQL, Redis e o próprio k6 na mesma máquina**:

| Cenário | Pico | Posições aceitas | Latência p95 | Erros | Gravadas no histórico |
|---|---|---|---|---|---|
| 1 posição por requisição | 12.000 req/s | ~610.000 | 1,9 ms (12 ms na pior de 4 rodadas) | 0% | 100% |
| Lotes de 100 | 40.000 posições/s | 2.039.900 | 1,8 ms | 0% | 100% |
| Lotes de 100, acima do limite | 70.000 posições/s | 2.734.500 (média de ~44.500/s) | 1,8 ms | 23% das requisições com 503 | 100% das aceitas |

As rodadas foram repetidas depois das últimas mudanças. A variação do p95 entre rodadas idênticas vem da máquina compartilhada (os outros containers e o navegador rodando junto).

Uma das rodadas encontrou um problema real: com o cache de veículos vazio, milhares de requisições simultâneas consultavam o mesmo veículo no banco ao mesmo tempo e esgotavam as conexões do PostgreSQL ("too many clients"). A correção tem duas partes: requisições simultâneas pelo mesmo veículo passaram a compartilhar uma única consulta, e o pool foi limitado a 50 conexões (`Maximum Pool Size=50`), para a requisição esperar uma conexão livre em vez de o banco recusar.

O limite de escrita ficou em torno de **45 mil posições por segundo**. Para comparação, uma frota de 10 mil ônibus enviando uma posição a cada 15 s gera cerca de 670 posições por segundo. Acima do limite, a API recusa com `503` + `Retry-After` e nada que foi aceito se perde.

## Próximos passos

- Usar `shapes.txt` do GTFS para medir a distância pelo traçado real da rua.
- Separar os dados por feed para ter várias cidades no mesmo banco.
- Particionar `vehicle_positions` por dia (ou usar TimescaleDB) para a limpeza virar um `DROP PARTITION` em vez de `DELETE`.
- Interpolar o movimento no mapa entre duas leituras do GTFS-Realtime.
- Exportar as métricas de ingestão (`SmartTransit.Tracking`) via OpenTelemetry.
- Trocar a fila em memória por um broker (RabbitMQ/Kafka) quando houver mais de uma instância recebendo posições, para não perder o que está na fila se uma instância cair.

## Créditos dos dados

- Paradas de Aracaju: © colaboradores do [OpenStreetMap](https://www.openstreetmap.org/copyright), licença [ODbL](https://opendatacommons.org/licenses/odbl/).
- GTFS e GTFS-Realtime de Belo Horizonte: Prefeitura de Belo Horizonte / BHTrans, [dados.pbh.gov.br](https://dados.pbh.gov.br/dataset/gtfs), licença CC-BY.
- `gtfs-realtime.proto`: The GTFS Specifications Authors, licença Apache 2.0.
- Mapa base: © colaboradores do OpenStreetMap.
