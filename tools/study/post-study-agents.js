// Renders any not-yet-posted study-agent result into a markdown file ready for `gh issue comment`.
// Tracks what has been posted in posted.json so re-running only emits new ones.
const fs = require('fs');
const S = __dirname;
const J = 'C:/Users/Muhammad/.claude/projects/C--Users-Muhammad-Desktop-Claude-mbiXaddin/835e3f79-dc17-437a-a8ec-0aff3c688d2b/subagents/workflows/wf_4406b423-842/journal.jsonl';
const STATE = S + '/posted.json';

const posted = fs.existsSync(STATE) ? JSON.parse(fs.readFileSync(STATE, 'utf8')) : [];

const results = [];
for (const line of fs.readFileSync(J, 'utf8').split('\n').filter(Boolean)) {
  try { const j = JSON.parse(line); if (j.type === 'result' && j.result) results.push(j.result); } catch (e) {}
}

const sev = { critical: '🔴', high: '🟠', medium: '🟡', low: '⚪' };
const out = [];

results.forEach((r, i) => {
  if (posted.includes(i)) return;
  if (!r.dimension) return;   // design/critique handled separately

  let md = '# Map — ' + r.dimension + '\n\n';
  md += '_Phase 1 of the study. Findings only — no proposals; the Design comment draws those together._\n\n';
  md += r.summary.trim() + '\n';

  if (r.costs && r.costs.length) {
    md += '\n## What it costs\n\n| what | measure | source |\n|---|---|---|\n';
    r.costs.forEach(c => {
      md += '| ' + c.what.replace(/\|/g, '\\|') + ' | **' + c.measure.replace(/\|/g, '\\|') + '** | `'
          + String(c.source).replace(/\|/g, '\\|').replace(/`/g, '') + '` |\n';
    });
  }

  if (r.facts && r.facts.length) {
    md += '\n## Established facts\n\n';
    r.facts.forEach(f => {
      md += '- **' + f.fact.trim() + '**  \n  `' + String(f.where).replace(/`/g, '') + '`';
      if (f.why) md += '  \n  *Rationale in the code:* ' + f.why.trim();
      md += '\n';
    });
  }

  if (r.problems && r.problems.length) {
    md += '\n## Problems found\n\n';
    r.problems
      .slice()
      .sort((a, b) => ['critical', 'high', 'medium', 'low'].indexOf(a.severity) - ['critical', 'high', 'medium', 'low'].indexOf(b.severity))
      .forEach(p => {
        md += '### ' + (sev[p.severity] || '') + ' ' + p.severity.toUpperCase() + ' — ' + p.problem.trim() + '\n\n';
        md += p.evidence.trim() + '\n\n';
      });
  }

  md += '\n---\n\n_Timings referenced here are from the machine described in the environment comment above — a 2012 dual-core i5-3337U running a Debug build. Counts and proportions are machine-independent; milliseconds are not._\n';

  const f = S + '/study-comment-' + i + '.md';
  fs.writeFileSync(f, md);
  out.push({ index: i, file: f, dimension: r.dimension, chars: md.length });
});

console.log(JSON.stringify(out, null, 1));
