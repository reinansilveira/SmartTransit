import argparse
import csv
import json
import math
import pathlib
import time
import urllib.error
import urllib.parse
import urllib.request
from collections import defaultdict

OVERPASS = "https://overpass-api.de/api/interpreter"
AREA = 'area["name"="Aracaju"]["admin_level"="8"]->.a;'
ROAD_TYPES = "trunk|primary|secondary|tertiary|residential|unclassified"
MIN_SPACING_METERS = 250
CROSS_STREET_METERS = 80

LINES = [
    {
        "id": "101",
        "name": "Centro / Zona Sul via Beira Mar",
        "color": "1E88E5",
        "roads": [
            "Avenida Rio Branco",
            "Avenida Ivo do Prado",
            "Avenida Paulo Barreto de Menezes",
            "Avenida Antônio Alves",
            "Avenida Desembargador José Antônio de Andrade Gois",
        ],
    },
    {
        "id": "102",
        "name": "Corredor Norte",
        "color": "E53935",
        "roads": [
            "Avenida Visconde de Maracaju",
            "Avenida General Euclides Figueiredo",
        ],
    },
    {
        "id": "103",
        "name": "Centro / Tancredo Neves",
        "color": "43A047",
        "roads": [
            "Avenida Barão de Maruim",
            "Avenida Desembargador Maynard",
            "Avenida Augusto Franco",
            "Avenida Presidente Tancredo Neves",
        ],
    },
    {
        "id": "104",
        "name": "Hermes Fontes / Jardins",
        "color": "FB8C00",
        "roads": [
            "Avenida Hermes Fontes",
            "Avenida Adélia Franco",
            "Avenida Empresário José Carlos Silva",
            "Avenida Josino José de Almeida",
        ],
    },
]


def overpass(query, cache):
    if cache and cache.exists():
        return json.loads(cache.read_text(encoding="utf-8"))["elements"]

    data = urllib.parse.urlencode({"data": f"[out:json][timeout:150];{query}"}).encode()
    request = urllib.request.Request(OVERPASS, data=data, headers={"User-Agent": "SmartTransit-gtfs-generator/1.0"})
    for attempt in range(1, 4):
        try:
            with urllib.request.urlopen(request, timeout=300) as response:
                payload = json.load(response)
            break
        except (TimeoutError, urllib.error.URLError):
            if attempt == 3:
                raise
            time.sleep(15 * attempt)

    if cache:
        cache.parent.mkdir(parents=True, exist_ok=True)
        cache.write_text(json.dumps(payload), encoding="utf-8")
    return payload["elements"]


def to_xy(lat, lon):
    return lon * 111_320 * math.cos(math.radians(-10.95)), lat * 110_574


def meters(a, b):
    ax, ay = to_xy(*a)
    bx, by = to_xy(*b)
    return math.hypot(ax - bx, ay - by)


def segment_distance(p, a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]
    length = dx * dx + dy * dy
    t = 0 if length == 0 else max(0, min(1, ((p[0] - a[0]) * dx + (p[1] - a[1]) * dy) / length))
    return math.hypot(p[0] - a[0] - t * dx, p[1] - a[1] - t * dy)


def short_road(name):
    for long, short in (("Avenida ", "Av. "), ("Rua ", "R. "), ("Rodovia ", "Rod. "), ("Travessa ", "Tv. "), ("Praça ", "Pç. ")):
        if name.startswith(long):
            return short + name[len(long):]
    return name


def nearby_roads(stops, ways):
    grid = defaultdict(list)
    for way in ways:
        points = [to_xy(p["lat"], p["lon"]) for p in way["geometry"]]
        for a, b in zip(points, points[1:]):
            for x, y in (a, b):
                grid[(int(x // 200), int(y // 200))].append((a, b, way["tags"]["name"]))

    result = {}
    for stop in stops:
        p = to_xy(stop["lat"], stop["lon"])
        gx, gy = int(p[0] // 200), int(p[1] // 200)
        best = {}
        for i in (-1, 0, 1):
            for j in (-1, 0, 1):
                for a, b, name in grid[(gx + i, gy + j)]:
                    d = segment_distance(p, a, b)
                    if d < best.get(name, math.inf):
                        best[name] = d
        result[stop["id"]] = sorted(best.items(), key=lambda kv: kv[1])
    return result


def stop_name(stop, roads):
    own = stop.get("tags", {}).get("name")
    if own and not any(ch.isdigit() for ch in own):
        return own
    if not roads:
        return f"Parada {stop['id']}"
    main = roads[0][0]
    cross = next((name for name, d in roads[1:] if d <= CROSS_STREET_METERS and name != main), None)
    return f"{short_road(main)} / {short_road(cross)}" if cross else short_road(main)


def axis(points):
    xy = [to_xy(p["lat"], p["lon"]) for p in points]
    mx = sum(x for x, _ in xy) / len(xy)
    my = sum(y for _, y in xy) / len(xy)
    sxx = sum((x - mx) ** 2 for x, _ in xy)
    syy = sum((y - my) ** 2 for _, y in xy)
    sxy = sum((x - mx) * (y - my) for x, y in xy)
    angle = 0.5 * math.atan2(2 * sxy, sxx - syy)
    ux, uy = math.cos(angle), math.sin(angle)
    return lambda lat, lon: (to_xy(lat, lon)[0] - mx) * ux + (to_xy(lat, lon)[1] - my) * uy


def road_segment(candidates, position):
    project = axis(candidates)
    ordered = sorted(candidates, key=lambda s: project(s["lat"], s["lon"]))
    if position is not None:
        entry = project(*position)
        forward = [s for s in ordered if project(s["lat"], s["lon"]) >= entry - 100]
        backward = [s for s in reversed(ordered) if project(s["lat"], s["lon"]) <= entry + 100]
        options = [o for o in (forward, backward) if o]
        ordered = min(options, key=lambda o: meters(position, (o[0]["lat"], o[0]["lon"])))
    return nearest_neighbor_path(ordered)


def nearest_neighbor_path(stops):
    remaining = list(stops[1:])
    path = [stops[0]]
    while remaining:
        last = (path[-1]["lat"], path[-1]["lon"])
        nearest = min(remaining, key=lambda s: meters(last, (s["lat"], s["lon"])))
        remaining.remove(nearest)
        path.append(nearest)
    return path


def build_line(line, stops_by_road):
    sequence = []
    position = None
    for road in line["roads"]:
        candidates = [s for s in stops_by_road.get(road, []) if s not in sequence]
        if len(candidates) < 2:
            continue
        for stop in road_segment(candidates, position):
            point = (stop["lat"], stop["lon"])
            if sequence and meters((sequence[-1]["lat"], sequence[-1]["lon"]), point) < MIN_SPACING_METERS:
                continue
            sequence.append(stop)
            position = point
    return sequence


def write_csv(path, header, rows):
    with open(path, "w", newline="", encoding="utf-8") as file:
        writer = csv.writer(file, lineterminator="\n")
        writer.writerow(header)
        writer.writerows(rows)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("output", type=pathlib.Path)
    parser.add_argument("--cache", type=pathlib.Path)
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)

    stops = overpass(f'{AREA}node["highway"="bus_stop"](area.a);out body;',
                     args.cache / "stops.json" if args.cache else None)
    ways = overpass(f'{AREA}way["highway"~"^({ROAD_TYPES})$"]["name"](area.a);out tags geom;',
                    args.cache / "roads.json" if args.cache else None)
    roads = nearby_roads(stops, ways)

    stops_by_road = defaultdict(list)
    for stop in stops:
        if roads[stop["id"]]:
            stops_by_road[roads[stop["id"]][0][0]].append(stop)

    write_csv(args.output / "agency.txt",
              ["agency_id", "agency_name", "agency_url", "agency_timezone", "agency_lang"],
              [["ST", "SmartTransit (linhas de exemplo)", "https://github.com/reinansilveira/SmartTransit", "America/Maceio", "pt"]])
    write_csv(args.output / "calendar.txt",
              ["service_id", "monday", "tuesday", "wednesday", "thursday", "friday", "saturday", "sunday", "start_date", "end_date"],
              [["UTIL", 1, 1, 1, 1, 1, 0, 0, "20260101", "20271231"]])
    write_csv(args.output / "stops.txt",
              ["stop_id", "stop_code", "stop_name", "stop_lat", "stop_lon", "location_type"],
              [[f"osm-{s['id']}", "", stop_name(s, roads[s["id"]]), f"{s['lat']:.7f}", f"{s['lon']:.7f}", 0]
               for s in sorted(stops, key=lambda s: s["id"])])

    routes, trips, stop_times = [], [], []
    for line in LINES:
        sequence = build_line(line, stops_by_road)
        routes.append([line["id"], "ST", line["id"], line["name"], 3, line["color"], "FFFFFF"])
        for direction, ordered in ((0, sequence), (1, list(reversed(sequence)))):
            trip_id = f"{line['id']}-{'IDA' if direction == 0 else 'VOLTA'}"
            trips.append([line["id"], "UTIL", trip_id, direction])
            for index, stop in enumerate(ordered):
                minutes = 6 * 60 + index * 2
                clock = f"{minutes // 60:02d}:{minutes % 60:02d}:00"
                stop_times.append([trip_id, clock, clock, f"osm-{stop['id']}", index + 1])
        print(f"{line['id']} {line['name']}: {len(sequence)} paradas")

    write_csv(args.output / "routes.txt",
              ["route_id", "agency_id", "route_short_name", "route_long_name", "route_type", "route_color", "route_text_color"],
              routes)
    write_csv(args.output / "trips.txt", ["route_id", "service_id", "trip_id", "direction_id"], trips)
    write_csv(args.output / "stop_times.txt",
              ["trip_id", "arrival_time", "departure_time", "stop_id", "stop_sequence"], stop_times)
    print(f"{len(stops)} paradas gravadas em {args.output}")


if __name__ == "__main__":
    main()
