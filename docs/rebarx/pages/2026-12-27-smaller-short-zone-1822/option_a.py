import sys
src=open("tools/rebarx/pile_model.py",encoding="utf-8").read()
new='''def filled_sizes(zones, s):
    """#1822: smaller bars between two zones of larger ones, over less than a lap of the smaller of those two, take that size:
    a piece of them would lie wholly beside the bars that lap past it. Neighbouring zones of one size count together, and
    a zone filled can fill the one around it. Where the smaller bar runs on past a change its laps are whole: nothing changes."""
    zones = list(zones)
    while s["barPastSizeChange"] == "Larger":
        starts = [j for j, z in enumerate(zones) if not j or z["bar"] != zones[j - 1]["bar"]] + [len(zones)]
        for a, b in zip(starts[1:-1], starts[2:-1]):
            size = min(zones[a - 1]["bar"], zones[b]["bar"])
            filled = [dict(z, bar=size, typedBar=z.get("typedBar", z["bar"])) for z in zones[a:b]]
            if zones[a]["bar"] < size and zones[b - 1]["to"] - zones[a]["from"] < min(MainLaps(s, zones).zone(z) for z in filled) - TOL:
                zones[a:b] = filled
                break
        else:
            break
    return zones


def continued_zones('''
assert src.count("def continued_zones(")==1
src=src.replace("def continued_zones(",new,1)
k='zones["longitudinal"] = head_layout([dict(z, inside=inside, headCover=c) for z in zones["longitudinal"]], s, rise)'
assert src.count(k)==1
src=src.replace(k,'zones["longitudinal"] = filled_sizes(zones["longitudinal"], s)\n        '+k,1)
k='''                if "through" in z:
                    issues.append(issue("Z-04", "Info", type=mark, typed=int(z["entered"]["count"]), actual=z["count"],
                                        **{"from": z["from"], "to": z["to"]}))'''
assert src.count(k)==1
src=src.replace(k,'''                if "through" in z or "typedBar" in z:
                    size = {"typedBar": z["typedBar"], "bar": z["bar"]} if "typedBar" in z else {}
                    issues.append(issue("Z-04", "Info", type=mark, typed=int(z.get("entered", z)["count"]), actual=z["count"],
                                        **{"from": z["from"], "to": z["to"]}, **size))''',1)
open(sys.argv[1],"w",encoding="utf-8",newline="\n").write(src)
