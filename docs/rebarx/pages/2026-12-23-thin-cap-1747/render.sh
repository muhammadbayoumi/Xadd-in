B=cases/14-thin-cap/14-thin-cap.xlsx
python -X utf8 -P runcase.py main bin/Cases.exe $B out/T &
python -X utf8 -P runcase.py main bin/Cases.exe $B out/S "Bar projection=19" &
RXLEG=300 python -X utf8 -P runcase.py main bin/Cases.exe $B out/E "Bar projection=19" &
wait
