// Offline study, main 723e5d27. The values and sources are captured, never computed by this page.
// The presentation order below is independent of workbook column order.
const topics = [
  { group: "Project setup", id: "codes", title: "Codes & standards", icon: "book", rows: [
    {"name":"Detailing reference","type":"Choice","choices":["ACI 318-25"],"source":"Checks each pile's cage and warns; no bar changes","start":"ACI 318-25","blank":"ACI 318-25"},
    {"name":"Bar shape reference","type":"Choice","choices":["BS 8666:2020","BS 8666:2005"],"start":"BS 8666:2020","blank":"BS 8666:2020"},
    {"name":"Round as the code says","type":"Boolean","source":"BS 8666: cut lengths up to the next 25 mm, dimensions to 5 mm. Cleared: cut lengths up to the next mm, dimensions as worked out","start":"On","blank":"On"}
  ] },
  { group: "Project setup", id: "materials", title: "Materials & sizes", icon: "ruler", rows: [
    {"name":"Concrete grade","type":"Text","source":"The engineer","start":"","blank":"30 MPa"},
    {"name":"Steel grade","type":"Text","source":"The engineer","start":"B500B","blank":"420 MPa","override":true},
    {"name":"Bar sizes","type":"Text","unit":"mm","start":"8, 10, 12, 16, 20, 25, 32, 40","blank":"8, 10, 12, 16, 20, 25, 32, 40 mm"},
    {"name":"Maximum aggregate size","type":"Number","unit":"mm","source":"Leave blank to keep the minimum clear spacing at laps.","start":"","blank":"Keep minimum spacing"},
    {"name":"Steel density, ρ","type":"Fixed","unit":"kg/m³","start":"7850","source":"Nominal density of steel bars"},
    {"name":"Bar mass, μ","type":"Fixed","unit":"kg/m","start":"ρ × π × (d / 1000)² / 4","source":"Steel density 7850 kg/m³ times the bar's nominal area; d in mm"}
  ] },
  { group: "Design", id: "cover", title: "Cover & spacing", icon: "cover", rows: [
    {"name":"Cover","type":"Number","unit":"mm","source":"The engineer; a pile type may give its own","start":"75","blank":"By pile type","override":true},
    {"name":"Bottom cover","type":"Number","unit":"mm","source":"The engineer; a pile type may give its own; blank = 75 mm","start":"75","blank":"75 mm","example":"90","override":true},
    {"name":"Minimum clear spacing","type":"Number","unit":"mm","required":true,"source":"At 100 mm, laps allow 80 mm with aggregate up to 20 mm. Other limits apply everywhere.","start":"100","blank":"100 mm"},
    {"name":"Lap clear spacing","type":"Choice","choices":["Pair as one bar","Each bar alone"],"start":"Pair as one bar","blank":"Pair as one bar"}
  ] },
  { group: "Design", id: "laps", title: "Laps & bundles", icon: "overlap", rows: [
    {"name":"Longitudinal lap","type":"Number","unit":"d","start":"","lap":0,"example":"60","override":true},
    {"name":"Spiral lap","type":"Number","unit":"d","start":"","lap":1,"example":"60","override":true},
    {"name":"Ring lap","type":"Number","unit":"d","start":"","lap":2,"example":"60","override":true},
    {"name":"Stagger of the laps in a bundle","type":"Choice","choices":["1.3 laps","One lap"],"source":"EN 1992-1-1 §8.9.3(3): 1.3 laps. ACI 318-25 §25.6.1.7: one lap. A blank lap is 20 % longer for 3 bars, §25.6.1.5","start":"1.3 laps","blank":"1.3 laps"},
    {"name":"Minimum lap","type":"Fixed","unit":"mm","start":"300","source":"ACI 318-19 Table 25.5.2.1 and §25.7.3.6"}
  ] },
  { group: "Design", id: "head", title: "Pile head", icon: "head", rows: [
    {"name":"Bar projection","type":"Number","unit":"d","source":"Above pile cut-off, excluding embedment. Blank uses ACI 318-25 tension development length (Ld). Enter 0 for none, or a number in d or mm.","start":"40","blank":"Development length (Ld)","override":true},
    {"name":"Bar projection unit","type":"Choice","choices":["d","mm"],"start":"d","blank":"d"},
    {"name":"Embedment","type":"Number","unit":"mm","source":"Min. 75 mm: IBC 2018 §1810.3.11. Default 100 mm: CRSI pile caps guide, 4 in. for concrete piles","start":"100","blank":"0 mm","override":true},
    {"name":"Spiral and rings 75 mm from head","type":"Boolean","source":"ACI MNL-66(20), FND-150 item 9. Cleared: they start at the pile head","start":"On","blank":"On"},
    {"name":"Spiral into the pile cap","type":"Boolean","source":"Off: the spiral and rings stop at the pile head. On: they go on round the bars in the cap","start":"Off","blank":"Off"},
    {"name":"Spiral height in the pile cap","type":"Number","unit":"mm","source":"Above pile cut-off; blank = 75 mm below the bars' ends","start":"","blank":"75 mm below bar ends"}
  ] },
  { group: "Design", id: "concrete", title: "Concrete & testing", icon: "list", rows: [
    {"name":"Slump","type":"Text","source":"The engineer","start":"","debug":true},
    {"name":"Piling method","type":"Text","start":"","debug":true},
    {"name":"Pile tests","type":"Text","source":"The engineer","start":"","debug":true},
    {"name":"Over-casting","type":"Number","unit":"mm","source":"Blank = 1000 mm","start":"1000","debug":true,"blank":"1000 mm"},
    {"name":"Position tolerance","type":"Number","unit":"mm","source":"The engineer; blank = 75 mm","start":"75","debug":true,"blank":"75 mm"},
    {"name":"Verticality tolerance","type":"Number","unit":"1:N","source":"The engineer; blank = 75, for 1:75","start":"75","debug":true,"blank":"1:75"},
    {"name":"CSL tube diameter","type":"Number","unit":"mm","source":"The engineer; blank = 50 mm","start":"50","debug":true,"blank":"50 mm"},
    {"name":"CSL tube projection","type":"Number","unit":"mm","source":"Blank = 1000 mm","start":"1000","debug":true,"blank":"1000 mm"}
  ] },
  { group: "Detailing & fabrication", id: "zones", title: "Zone changes", icon: "zones", rows: [
    {"name":"Bar past size change","type":"Choice","choices":["Larger","Smaller"],"source":"Lap: the larger bar's, ACI 318-19 §25.5.2.2. Smaller: the designer decides, §25.4.1.1","start":"Larger","blank":"Larger"},
    {"name":"Added bars start","type":"Choice","choices":["At zone top","One lap above","At lower cage start"],"source":"Default is the zone top. At lower cage start extends matching bars only.","start":"At zone top","blank":"At zone top"},
    {"name":"Bars past zone change","type":"Choice","choices":["None","One lap","Typed length"],"source":"Default: the design drawing's zone end","start":"None","blank":"None"},
    {"name":"Length past zone change","type":"Number","unit":"mm","start":"","blank":"No typed length"}
  ] },
  { group: "Detailing & fabrication", id: "ties", title: "Spirals & rings", icon: "spiral", rows: [
    {"name":"Spiral end turns","type":"Choice","choices":["One and a half","None"],"start":"One and a half","blank":"One and a half"},
    {"name":"Ring distribution","type":"Choice","choices":["From top with bottom ring","Even with both ends","From top"],"start":"From top with bottom ring","blank":"From top with bottom ring"},
    {"name":"Minimum spacers per level","type":"Number","source":"The detailer; blank = 4","start":"4","debug":true,"blank":"4"},
    {"name":"Maximum spacer level spacing","type":"Number","unit":"mm","source":"The detailer; blank = 2400 mm","start":"2400","debug":true,"blank":"2400 mm"}
  ] },
  { group: "Detailing & fabrication", id: "joints", title: "Cage joints", icon: "joint", rows: [
    {"name":"Spiral at a cage joint","type":"Choice","choices":["Lap","Closing turns","Lap and closing turns"],"start":"","blank":"Review required","example":"Lap and closing turns","override":true},
    {"name":"Maximum lifted cage length","type":"Number","unit":"mm","source":"The crane; blank = the stock length","start":"","blank":"Stock length"}
  ] },
  { group: "Detailing & fabrication", id: "stock", title: "Stock & cutting", icon: "stock", rows: [
    {"name":"Stock length","type":"Number","unit":"mm","required":true,"source":"The supplier","start":"12000","blank":"12,000 mm"},
    {"name":"Full stock bars","type":"Choice","choices":["From top","From bottom"],"source":"The detailer","start":"From top","blank":"From top"}
  ] },
  { group: "Drawing sheet", id: "title", title: "Title block", icon: "sheet", rows: [
    {"name":"Project","type":"Text","start":"","example":"Tower A","override":true},
    {"name":"Legal owner","type":"Choice","choices":["Contractor","Contractor's designer","Owner's consultant","Owner's designer","PMO","Owner"],"start":"","blank":"Contractor","preview":true},
    {"name":"Drawn by","type":"Text","start":""},
    {"name":"Checked by","type":"Text","start":""},
    {"name":"Approved by","type":"Text","start":""}
  ] },
  { group: "Drawing sheet", id: "notes", title: "Key plan & notes", icon: "notes", rows: [
    {"name":"Key plan piles","type":"Choice","choices":["Type","Project","Chosen piles"],"start":"Type","blank":"Type"},
    {"name":"Show lap sections","type":"Boolean","source":"Add a section at the tightest gap if lap spacing fails or the bar count changes. Off by default.","start":"Off","blank":"Off"},
    {"name":"Test pile title","type":"Choice","choices":["TEST PILE TYPE <type>","PILE TYPE <type> (TEST PILE)"],"start":"TEST PILE TYPE <type>","blank":"TEST PILE TYPE <type>","debug":true},
    {"name":"Setting-out piles","type":"Choice","choices":["Key plan piles","Project","Type"],"start":"Key plan piles","blank":"Key plan piles","debug":true},
    {"name":"Coordinate grid","type":"Choice","choices":["WGS 84 / UTM zone 38N"],"start":"WGS 84 / UTM zone 38N","blank":"WGS 84 / UTM zone 38N","debug":true},
    {"name":"Project notes","type":"Text","start":""}
  ] }
];

// RebarXSettings.LapSource for the sample grades. Unknown pairs have no cached answer.
const gradeLookup = {
  "420|C40/50": "case1",
  "B500B|": "case2",
  "|C30/37": "case3",
  "|C35/45": "case4",
  "420|": "case3",
  "|": "case3",
  "B500B|C30/37": "case2",
  "420|C35/45": "case4",
  "B500B|C40/50": "case5",
  "B500B|C35/45": "case6",
  "|C40/50": "case1",
  "420|C30/37": "case3"
};
const lapSources = {
  "case1": [
    "ACI 318-25 §25.4.2.3, §25.5.2.1 Class B (f'c 40, fy 420): blank = 42d to 19 mm, 51d from 20 mm",
    "ACI 318-25 §13.4.4.1.1(e) Class B, min. 48d §25.7.3.6 (f'c 40, fy 420): blank = 48d to 19 mm, 51d from 20 mm",
    "Not from the code: blank = 48d, as a spiral under 20 mm; a welded ring takes its weld"
  ],
  "case2": [
    "ACI 318-25 §25.4.2.3, §25.5.2.1 Class B (f'c 30, fy 500): blank = 65d to 19 mm, 81d from 20 mm",
    "ACI 318-25 §13.4.4.1.1(e) Class B, min. 48d §25.7.3.6 (f'c 30, fy 500): blank = 65d to 19 mm, 81d from 20 mm",
    "Not from the code: blank = 65d, as a spiral under 20 mm; a welded ring takes its weld"
  ],
  "case3": [
    "ACI 318-25 §25.4.2.3, §25.5.2.1 Class B (f'c 30, fy 420): blank = 48d to 19 mm, 60d from 20 mm",
    "ACI 318-25 §13.4.4.1.1(e) Class B, min. 48d §25.7.3.6 (f'c 30, fy 420): blank = 48d to 19 mm, 60d from 20 mm",
    "Not from the code: blank = 48d, as a spiral under 20 mm; a welded ring takes its weld"
  ],
  "case4": [
    "ACI 318-25 §25.4.2.3, §25.5.2.1 Class B (f'c 35, fy 420): blank = 44d to 19 mm, 55d from 20 mm",
    "ACI 318-25 §13.4.4.1.1(e) Class B, min. 48d §25.7.3.6 (f'c 35, fy 420): blank = 48d to 19 mm, 55d from 20 mm",
    "Not from the code: blank = 48d, as a spiral under 20 mm; a welded ring takes its weld"
  ],
  "case5": [
    "ACI 318-25 §25.4.2.3, §25.5.2.1 Class B (f'c 40, fy 500): blank = 57d to 19 mm, 70d from 20 mm",
    "ACI 318-25 §13.4.4.1.1(e) Class B, min. 48d §25.7.3.6 (f'c 40, fy 500): blank = 57d to 19 mm, 70d from 20 mm",
    "Not from the code: blank = 57d, as a spiral under 20 mm; a welded ring takes its weld"
  ],
  "case6": [
    "ACI 318-25 §25.4.2.3, §25.5.2.1 Class B (f'c 35, fy 500): blank = 61d to 19 mm, 75d from 20 mm",
    "ACI 318-25 §13.4.4.1.1(e) Class B, min. 48d §25.7.3.6 (f'c 35, fy 500): blank = 61d to 19 mm, 75d from 20 mm",
    "Not from the code: blank = 61d, as a spiral under 20 mm; a welded ring takes its weld"
  ]
};
const details = [
  {
    "id": "lap",
    "label": "Lap",
    "scope": "supported"
  },
  {
    "id": "turns",
    "label": "Closing turns",
    "scope": "supported"
  },
  {
    "id": "both",
    "label": "Lap + closing turns",
    "scope": "supported"
  },
  {
    "id": "mechanical",
    "label": "Mechanical",
    "scope": "conditional"
  },
  {
    "id": "welded",
    "label": "Welded",
    "scope": "conditional"
  }
];
// Canned responses represent what the project would supply, including the affected pile types.
const example = {
  cover: [{type: 'P3', value: '100 mm'}],
  stock: 'Stock length is empty; 12,000 mm is used. Type it in Settings.',
  detail: 'Review required. Confirm the joint detail and its scope before choosing a connection.'
};
