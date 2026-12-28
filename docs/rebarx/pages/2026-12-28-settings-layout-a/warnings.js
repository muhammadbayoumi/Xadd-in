// Wording for the study, from the PileRules summaries. Grouping and availability follow #2633.
const warningRules = [
  {"rule":"V-01","group":"Piles","title":"Unusable value","when":"A required number is missing or outside its range. A default may be used.","always":true},
  {"rule":"V-02","group":"Piles","title":"Missing pile type mark","when":"A pile type has no mark and its row is left out.","always":true},
  {"rule":"V-03","group":"Piles","title":"Repeated pile type mark","when":"Several types have the same mark. Only the first row is scheduled.","always":true},
  {"rule":"V-04","group":"Piles","title":"Unknown pile type","when":"A zone or pile refers to a type that is missing from Pile types.","always":true},
  {"rule":"V-05","group":"Piles","title":"Shortened bar marks","when":"The pile type mark is too long to fit in the bar mark."},
  {"rule":"V-06","group":"Piles","title":"Short cage","when":"The cage is shorter than the pile diameter. Check the units."},
  {"rule":"P-01","group":"Piles","title":"Repeated pile mark","when":"More than one pile has the same mark.","always":true},
  {"rule":"P-02","group":"Piles","title":"Missing pile mark","when":"A pile has no mark.","always":true},
  {"rule":"P-03","group":"Piles","title":"No piles of this type","when":"The pile count is zero. Bars are listed for one pile with zero totals."},
  {"rule":"P-04","group":"Piles","title":"Incomplete coordinates","when":"The pile count differs from the number of coordinate pairs."},
  {"rule":"P-05","group":"Piles","title":"Pile levels and cage length","when":"The toe is above cut-off or the cage and bottom cover do not fit."},
  {"rule":"P-06","group":"Piles","title":"Pile count differs","when":"The typed count differs from the rows in Piles. The schedule uses the rows."},
  {"rule":"P-07","group":"Piles","title":"Different pile lengths","when":"Piles of the same type have different lengths."},
  {"rule":"P-08","group":"Piles","title":"Typed pile count used","when":"Piles contains other types but has no rows for this one.","info":true},
  {"rule":"P-09","group":"Piles","title":"Missing pile levels","when":"Only some piles of a type have both cut-off and toe levels."},
  {"rule":"S-01","group":"Cage","title":"Tight bar spacing","when":"Clear spacing falls below the project minimum. Touching bars still raise an error."},
  {"rule":"F-01","group":"Cage","title":"No room for a ring","when":"A ring cannot fit inside the main bars. Its zone is left out.","always":true},
  {"rule":"Z-01","group":"Cage","title":"Zone coverage","when":"Zones end short of the cage or extend beyond it."},
  {"rule":"Z-02","group":"Cage","title":"Missing reinforcement zones","when":"A required zone is absent or there is no room for its bars.","always":true},
  {"rule":"Z-03","group":"Cage","title":"Bundle change","when":"Bundled bars would change position or size at a zone boundary."},
  {"rule":"Z-04","group":"Cage","title":"Bars through a short zone","when":"Continuing bars change the count or size in a short zone."},
  {"rule":"Z-10","group":"Cage","title":"Bars outside their zone","when":"Bars start above or stop below the specified zone."},
  {"rule":"K-11","group":"Cage","title":"Cage split at stock length","when":"Stock length sets the lift limit because the project leaves it blank.","info":true},
  {"rule":"K-12","group":"Cage","title":"Cage over the lift limit","when":"A finished cage exceeds the maximum lifted length."},
  {"rule":"K-01","group":"Laps and bars","title":"Long lap or limited stagger","when":"A lap uses at least half a stock bar or the bar cannot take the stagger.","always":true},
  {"rule":"K-03","group":"Laps and bars","title":"Short lap","when":"A main bar or spiral lap falls below the minimum length."},
  {"rule":"K-04","group":"Laps and bars","title":"Short last bar","when":"At least half of the last bar in a run is lap.","info":true},
  {"rule":"K-05","group":"Laps and bars","title":"Overlapping laps","when":"The last bar in a run laps two bars at once.","info":true},
  {"rule":"K-06","group":"Laps and bars","title":"Multiple stock bars","when":"A run needs several stock bars and less than half the last bar is lap.","info":true},
  {"rule":"K-07","group":"Laps and bars","title":"Unknown steel grade","when":"Automatic lengths use the fallback steel grade.","always":true},
  {"rule":"K-08","group":"Laps and bars","title":"Concrete grade needs review","when":"An automatic length uses a low or unreadable concrete grade.","always":true},
  {"rule":"K-09","group":"Laps and bars","title":"Cube strength assumed","when":"One number for the concrete grade is read as cube strength."},
  {"rule":"K-10","group":"Laps and bars","title":"Short lap for three bars","when":"The typed lap falls short of the reference for a bundle of three."},
  {"rule":"K-14","group":"Laps and bars","title":"Insufficient stagger","when":"Lap starts in a bundle are closer together than specified."},
  {"rule":"K-15","group":"Laps and bars","title":"Level laps at a cage joint","when":"Bars in a bundle lap at the same level between cages."},
  {"rule":"Z-05","group":"Rings and spiral","title":"Empty ring zone","when":"One ring zone places no rings while another places some.","always":true},
  {"rule":"Z-06","group":"Rings and spiral","title":"Rings or spiral stop early","when":"The toe limit puts the last ring or turn above the cage end."},
  {"rule":"Z-07","group":"Rings and spiral","title":"Rounded spiral pitch","when":"The pitch used is smaller than the pitch entered."},
  {"rule":"Z-08","group":"Rings and spiral","title":"Empty spiral zone","when":"One spiral zone makes no turn while another makes turns.","always":true},
  {"rule":"Z-09","group":"Rings and spiral","title":"Last ring gap","when":"The final gap differs from the spacing entered for the zone."},
  {"rule":"Z-11","group":"Rings and spiral","title":"Ties at the head","when":"The first ring or spiral turn starts at the pile head."},
  {"rule":"K-02","group":"Rings and spiral","title":"Ring longer than stock","when":"A ring needs more than one stock length."},
  {"rule":"K-16","group":"Rings and spiral","title":"Spiral lap crosses a joint","when":"The lap between two spiral sizes extends past a cage joint."},
  {"rule":"K-17","group":"Rings and spiral","title":"Rounded ring lap","when":"Rounding changes the typed ring lap."},
  {"rule":"D-01","group":"Code checks","title":"Main bar count","when":"The zone has fewer main bars than the detailing reference requires."},
  {"rule":"D-02","group":"Code checks","title":"Main steel area","when":"The main steel ratio falls below the reference minimum."},
  {"rule":"D-03","group":"Code checks","title":"Main bar length","when":"The main bars stop above the depth required by the reference."},
  {"rule":"D-04","group":"Code checks","title":"Spiral bar size","when":"The spiral bar is smaller than the reference requires."},
  {"rule":"D-05","group":"Code checks","title":"Spiral end turns","when":"There are too few extra turns at the ends of the spiral."},
  {"rule":"D-06","group":"Code checks","title":"Spiral lap","when":"The typed spiral lap is shorter than the Class B splice."},
  {"rule":"D-07","group":"Code checks","title":"Concrete cover","when":"The cover falls below the reference minimum."},
  {"rule":"D-08","group":"Code checks","title":"Spiral pitch","when":"The pitch exceeds the limit for the amount of main steel."},
  {"rule":"C-01","group":"Pile cap","title":"Missing cap name","when":"A cap has no name. Its row is left out.","always":true},
  {"rule":"C-02","group":"Pile cap","title":"Repeated cap name","when":"Several caps have the same name. Only the first row is used.","always":true},
  {"rule":"C-03","group":"Pile cap","title":"Unknown cap","when":"A pile names a cap that does not appear in Pile caps.","always":true},
  {"rule":"C-04","group":"Pile cap","title":"Different cap thicknesses","when":"One pile type sits under caps of different thicknesses."},
  {"rule":"C-05","group":"Pile cap","title":"Projection exceeds cap space","when":"The typed projection extends past the available space in the thinnest cap."},
  {"rule":"C-06","group":"Pile cap","title":"Cap reinforcement cannot fit","when":"Cap steel lacks room, exceeds the projection or has no working spiral at the head.","always":true},
  {"rule":"K-13","group":"Pile cap","title":"Automatic bar projection","when":"The automatic projection reaches the top of the thinnest known cap."},
  {"rule":"V-07","group":"Sheet","title":"Long project name","when":"The name extends beyond the title block."}
];

const warningTopic = {
  group:'Project setup', id:'warnings', title:'Warnings', icon:'warning',
  rows:warningRules.map(rule=>{
    const choices=rule.rule==='Z-09'?['Only where it matters','Every difference','Off']:undefined;
    const start=choices?.[0]||'On';
    return {...rule, name:rule.rule, type:choices?'Choice':'Boolean', choices, start, blank:start};
  })
};
topics.splice(2,0,warningTopic);

// Simulated project findings, independent of the edit controls. Only this example has
// occurrences. Two piles with P-06 still account for one hidden rule in the footer.
const warningExample = [
  {id:'P-06', text:'The typed count differs from the rows in Piles for P1 and P2.'},
  {id:'S-01', text:'Clear spacing is below the project minimum for P3.'}
];
