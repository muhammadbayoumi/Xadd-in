export interface Wording {
  key: string;
  code: string;
  text: string;
  source: string;
  country: string;
  edition: string;
}

export interface Entry {
  key: string;
  unit: string;
  path: string[];
  aliases: string[];
  measurement: string;
  included: string;
  excluded: string;
  variants: Wording[];
}

export interface Filters {
  query: string;
  source: string;
  category: string;
  country: string;
  edition: string;
  unit: string;
}

export const emptyFilters: Filters = { query: '', source: '', category: '', country: '', edition: '', unit: '' };

export function normalize(text: string) {
  return text.normalize('NFKD').toLowerCase().replace(/[\u064b-\u065fـ]/g, '').replace(/ى/g, 'ي')
    .replace(/[٠-٩]/g, c => String(c.charCodeAt(0) - 1632))
    .replace(/[۰-۹]/g, c => String(c.charCodeAt(0) - 1776)).trim().replace(/\s+/g, ' ');
}

const compact = (s: string) => normalize(s).replace(/[.\s-]/g, '');

function oneEdit(a: string, b: string) {
  if (a.length < 4 || Math.abs(a.length - b.length) > 1) return false;
  let j = 0;
  while (j < Math.min(a.length, b.length) && a[j] === b[j]) j++;
  if (a.length === b.length) return a.slice(j + 1) === b.slice(j + 1);
  return a.length > b.length ? a.slice(j + 1) === b.slice(j) : a.slice(j) === b.slice(j + 1);
}

export function accepts(v: Wording, f: Filters) {
  return (!f.country || v.country === f.country) && (!f.edition || v.edition === f.edition);
}

export interface Match {
  item: Entry;
  wording: Wording;
  score: number;
  exactCode: boolean;
}

// One result per scope, regardless of how many descriptions match. Never fuzzy-match codes.
export function searchCatalogue(entries: Entry[], filters: Filters, preferred: ReadonlyMap<string, string>): Match[] {
  const q = normalize(filters.query);
  const key = compact(q);
  const tokens = q.split(' ');
  const matches: Match[] = [];
  for (const item of entries) {
    if (filters.unit && item.unit !== filters.unit) continue;
    if (filters.category && !item.path.includes(filters.category)) continue;
    const master = item.variants[0];
    const links = item.variants.slice(1).filter(v => accepts(v, filters) && (!filters.source || v.source === filters.source));
    // Project favorites carry one saved description, including its original source.
    if (item.variants.length === 1) {
      if (!accepts(master, filters) || (filters.source && master.source !== filters.source)) continue;
    } else if (!links.length && (filters.source || filters.country || filters.edition)) continue;
    const variants = [master, ...links];
    const exact = key ? variants.find(v => compact(v.code) === key) : undefined;
    let score = 0;
    if (q) {
      const texts = variants.map(v => normalize(v.text));
      const aliases = item.aliases.map(normalize);
      const corpus = [...texts, ...aliases, ...item.path.map(normalize), ...variants.map(v => normalize(v.code))].join(' ');
      if (exact) score = 100;
      else if (texts.includes(q)) score = 95;
      else if (key && variants.some(v => compact(v.code).startsWith(key))) score = 90;
      else if (aliases.includes(q)) score = 85;
      else if (texts.some(t => t.startsWith(q) || t.startsWith('ال' + q))) score = 75;
      else if (texts.some(t => t.includes(q))) score = 70;
      else if (tokens.every(t => corpus.includes(t))) score = 55;
      else if (!/[0-9]/.test(q) && tokens.every(t => corpus.includes(t) || corpus.split(' ').some(w => oneEdit(t, w)))) score = 30;
      else continue;
    }
    const wording = filters.source ? links[0] ?? master : exact ?? variants.find(v => v.key === preferred.get(item.key)) ?? master;
    matches.push({ item, wording, score, exactCode: Boolean(exact) });
  }
  return matches.sort((a, b) => b.score - a.score);
}
