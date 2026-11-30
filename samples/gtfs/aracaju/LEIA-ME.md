# Feed de exemplo de Aracaju

- **Paradas:** os 423 pontos de ônibus de Aracaju-SE mapeados no [OpenStreetMap](https://www.openstreetmap.org/copyright), com nome e posição reais. Dados © colaboradores do OpenStreetMap, disponíveis sob a licença [ODbL](https://opendatacommons.org/licenses/odbl/).
- **Linhas:** **fictícias**. Aracaju não publica GTFS, e o OpenStreetMap quase não tem as linhas urbanas da cidade. As 4 linhas seguem avenidas reais e passam só por paradas reais, mas o itinerário e os horários são inventados para demonstração.

Para gerar de novo a partir do OSM:

```bash
python3 tools/osm-gtfs/gerar_feed_aracaju.py samples/gtfs/aracaju
```
