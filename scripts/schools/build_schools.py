"""Builds the list of real special schools the planner can use, from the public GIAS register.

Get Information about Schools (GIAS) is the Department for Education's register of
establishments in England, published under the Open Government Licence v3.0. This script
reads its "all establishment data" CSV and keeps only what the planner needs about each
open special school in the chosen local authorities: its URN, name, authority, town,
postcode, age range and position. Nothing about any person is read or written.

Usage (from the repository root):

    pip install pyproj
    python scripts/schools/build_schools.py path/to/edubasealldataYYYYMMDD.csv [output.tsv]

It writes src/HomeToSchool.Core/Synthetic/Data/west-midlands-special-schools.tsv unless
another output path is given.
Run it again on a newer download to refresh the list.
"""

import csv
import sys
from collections import Counter
from pathlib import Path

from pyproj import Transformer

# The seven West Midlands metropolitan boroughs and the three shire counties around them,
# as GIAS names them.
AUTHORITIES = [
    "Birmingham", "Coventry", "Dudley", "Sandwell", "Solihull", "Walsall", "Wolverhampton",
    "Staffordshire", "Warwickshire", "Worcestershire",
]

# State-funded and non-maintained special schools: the places SEND home-to-school transport goes.
SPECIAL_TYPES = {
    "Community special school",
    "Foundation special school",
    "Non-maintained special school",
    "Academy special converter",
    "Academy special sponsor led",
    "Free schools special",
}

OUTPUT = Path(__file__).resolve().parents[2] / "src/HomeToSchool.Core/Synthetic/Data/west-midlands-special-schools.tsv"

# Every establishment in these authorities lies inside this box, from north Staffordshire
# to south Worcestershire and Warwickshire. A point outside it means a bad conversion or a
# bad record, and the script stops rather than write it.
LATITUDE_RANGE = (51.9, 53.3)
LONGITUDE_RANGE = (-2.8, -1.0)

REQUIRED = [
    "URN", "EstablishmentName", "LA (name)", "TypeOfEstablishment (name)", "EstablishmentStatus (name)",
    "StatutoryLowAge", "StatutoryHighAge", "Town", "Postcode", "Easting", "Northing",
]


def read_rows(path):
    # GIAS publishes its CSV in Windows-1252, not UTF-8.
    with open(path, newline="", encoding="cp1252") as handle:
        reader = csv.DictReader(handle)
        missing = [column for column in REQUIRED if column not in (reader.fieldnames or [])]
        if missing:
            sys.exit(f"The file is missing columns {missing}. Is it the GIAS 'all establishment data' CSV?")
        yield from reader


def clean(text):
    return " ".join((text or "").replace("\t", " ").split())


def main():
    if len(sys.argv) not in (2, 3):
        sys.exit(__doc__)
    output = Path(sys.argv[2]) if len(sys.argv) == 3 else OUTPUT

    to_wgs84 = Transformer.from_crs("EPSG:27700", "EPSG:4326", always_xy=True)
    schools, skipped_types, no_position = [], Counter(), []

    for row in read_rows(sys.argv[1]):
        if row["LA (name)"] not in AUTHORITIES or row["EstablishmentStatus (name)"] != "Open":
            continue

        kind = row["TypeOfEstablishment (name)"]
        if kind not in SPECIAL_TYPES:
            if "special" in kind.lower():
                skipped_types[kind] += 1
            continue

        easting, northing = row["Easting"].strip(), row["Northing"].strip()
        if not easting or not northing or easting == "0" or northing == "0":
            no_position.append(clean(row["EstablishmentName"]))
            continue

        longitude, latitude = to_wgs84.transform(float(easting), float(northing))
        if not (LATITUDE_RANGE[0] <= latitude <= LATITUDE_RANGE[1] and LONGITUDE_RANGE[0] <= longitude <= LONGITUDE_RANGE[1]):
            sys.exit(f"{row['URN']} {row['EstablishmentName']} converts to {latitude}, {longitude}, outside the West Midlands.")

        schools.append({
            "Urn": row["URN"].strip(),
            "Name": clean(row["EstablishmentName"]),
            "Authority": row["LA (name)"],
            "Town": clean(row["Town"]),
            "Postcode": clean(row["Postcode"]),
            "Latitude": f"{latitude:.6f}",
            "Longitude": f"{longitude:.6f}",
            "LowAge": row["StatutoryLowAge"].strip(),
            "HighAge": row["StatutoryHighAge"].strip(),
            "Type": kind,
        })

    if not schools:
        sys.exit("No schools matched. Check the file and the authority names.")

    schools.sort(key=lambda school: (school["Authority"], school["Name"]))
    urns = [school["Urn"] for school in schools]
    if len(urns) != len(set(urns)):
        sys.exit("Two rows share a URN, which GIAS should never produce.")

    output.parent.mkdir(parents=True, exist_ok=True)
    with open(output, "w", newline="", encoding="utf-8") as handle:
        writer = csv.DictWriter(handle, fieldnames=list(schools[0]), delimiter="\t", lineterminator="\n")
        writer.writeheader()
        writer.writerows(schools)

    counts = Counter(school["Authority"] for school in schools)
    print(f"Wrote {len(schools)} schools to {output}")
    for authority in AUTHORITIES:
        print(f"  {authority}: {counts.get(authority, 0)}")
        if counts.get(authority, 0) == 0:
            print(f"  WARNING: no schools found for {authority}")
    if skipped_types:
        print("Left out (other special types):", dict(skipped_types))
    if no_position:
        print("Left out (no position recorded):", no_position)


if __name__ == "__main__":
    main()
