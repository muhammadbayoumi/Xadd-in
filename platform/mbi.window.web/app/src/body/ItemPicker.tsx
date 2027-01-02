import { Fragment, useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react';
import { Icon } from '../Icon';
import type { Line, ListData, Send } from './ItemList';
import { accepts, emptyFilters, searchCatalogue } from './catalogueSearch';
import type { Entry, Filters, Match, Wording } from './catalogueSearch';
import './itemPicker.css';

const drawings = {
  star: 'm12 2 3 6 7 1-5 5 1.2 7L12 17.7 5.8 21 7 14 2 9l7-1z',
  filters: 'M3 7h4m4 0h10M3 17h10m4 0h4M11 7a2.4 2.4 0 1 1-4.8 0 2.4 2.4 0 1 1 4.8 0M17.8 17a2.4 2.4 0 1 1-4.8 0 2.4 2.4 0 1 1 4.8 0',
  tree: 'M3 3h6v6H3zM15 9h6v5h-6zM15 17h6v5h-6zM6 9v9a1.5 1.5 0 0 0 1.5 1.5H15M6 11.5h9',
  recent: 'M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0M12 6v6l4 2',
};

function SymbolIcon({ name }: { name: keyof typeof drawings }) {
  return <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.65"
    strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d={drawings[name]} /></svg>;
}

function unique(values: string[]) { return [...new Set(values.filter(Boolean))]; }

function PickFilter({ name, options, value, all, change }: {
  name: string; options: string[]; value: string; all: string; change: (value: string) => void;
}) {
  return <select aria-label={name} value={value} onChange={e => change(e.target.value)}>
    <option value="">{all}</option>
    {options.map(item => <option key={item}>{item}</option>)}
  </select>;
}

function Categories({ paths, choose, selected, level = 0 }: {
  paths: string[][]; choose: (name: string) => void; selected: string; level?: number;
}) {
  const [closed, setClosed] = useState<string[]>([]);
  return <div className="catalog-tree">{unique(paths.map(path => path[level])).map(name => {
    const children = paths.filter(path => path[level] === name && path.length > level + 1);
    const expanded = !closed.includes(name);
    return <Fragment key={name}>
      <div className="catalog-node">
        {children.length ? <button className="button" data-kind="icon" aria-expanded={expanded}
          aria-label={(expanded ? 'Collapse ' : 'Expand ') + name}
          onClick={() => setClosed(expanded ? closed.concat(name) : closed.filter(n => n !== name))}>
          <Icon name={expanded ? 'chevron-down' : 'chevron-right'} /></button> : <span />}
        <button className="button" data-kind="quiet" aria-pressed={selected === name} onClick={() => choose(name)}>{name}</button>
      </div>
      {expanded && children.length > 0 && <Categories paths={children} choose={choose} selected={selected} level={level + 1} />}
    </Fragment>;
  })}</div>;
}

type Tab = 'All items' | 'Favorites' | 'Recent';
type Selection = { item: Entry; wording: Wording; id: string };

// A saved pricing configuration keeps its own key, even when its master appears elsewhere.
function savedEntries(lines: Line[], catalogue: Entry[]) {
  return lines.map(line => {
    const match = catalogue.find(item => item.variants.some(v => v.key === line.descriptionKey));
    const saved = match?.variants.find(v => v.key === line.descriptionKey);
    const wording: Wording = { key: line.key, code: line.code, text: line.description, source: saved?.source ?? 'Project',
      country: saved?.country ?? '', edition: saved?.edition ?? '' };
    return { key: line.key, unit: line.unit, path: match?.path ?? ['Project'], aliases: match?.aliases ?? [],
      measurement: match?.measurement ?? 'Project item', included: match?.included ?? line.settings[0] ?? 'Project item',
      excluded: match?.excluded ?? 'Unspecified', variants: [wording], master: match?.key, rate: line.rate };
  });
}

export function ItemPicker({ data, favorites, close, send }: {
  data: ListData; favorites: boolean; close: () => void; send: Send;
}) {
  const dialog = useRef<HTMLDialogElement>(null);
  const input = useRef<HTMLInputElement>(null);
  const results = useRef<HTMLDivElement>(null);
  const [filters, setFilters] = useState(() => ({ ...emptyFilters, source: data.preferredSource ?? '' }));
  const [tab, setTab] = useState<Tab>(favorites ? 'Favorites' : 'All items');
  const [panel, setPanel] = useState<'tree' | 'filters' | ''>('');
  const [focus, setFocus] = useState('');
  const [open, setOpen] = useState('');
  const [basket, setBasket] = useState(false);
  const [selected, setSelected] = useState(new Map<string, Selection>());
  const [preferred, setPreferred] = useState(new Map<string, string>());
  const { catalogue } = data;
  const allSources = useMemo(() => catalogue.flatMap(item => item.variants.slice(1)), [catalogue]);
  const pinned = useMemo(() => savedEntries(data.favorites, catalogue), [data.favorites, catalogue]);
  const recent = useMemo(() => {
    const latest = new Map<string, string>();
    for (const line of [...data.items].reverse()) {
      const item = catalogue.find(entry => entry.variants.some(v => v.key === line.descriptionKey));
      if (item && !latest.has(item.key)) latest.set(item.key, line.descriptionKey);
    }
    return latest;
  }, [data.items, catalogue]);
  const rows = useMemo(() => {
    const list = tab === 'Favorites' ? pinned : tab === 'Recent'
      ? [...recent.keys()].flatMap(key => catalogue.filter(entry => entry.key === key)) : catalogue;
    return searchCatalogue(list, filters, tab === 'Recent' ? new Map([...recent, ...preferred]) : preferred);
  }, [catalogue, recent, pinned, filters, tab, preferred]);
  const current = rows.find(row => row.item.key === focus) ?? rows[0];
  const advanced = [filters.unit, filters.country, filters.edition].filter(Boolean).length;
  const saved = (item: Entry) => pinned.find(p => p.key === item.key);
  const masterId = (item: Entry) => saved(item)?.master ?? item.key;
  const picked = (item: Entry) => selected.get(masterId(item));
  const existing = (item: Entry) => data.favorites.find(f => f.key === item.key ||
    item.variants.some(v => v.key === f.descriptionKey));
  const different = (row: Match) => picked(row.item) && picked(row.item)?.id !== row.wording.key;

  useLayoutEffect(() => {
    const d = dialog.current!;
    d.showModal();
    input.current?.focus();
    return () => d.close();
  }, []);
  useEffect(() => { if (results.current) results.current.scrollTop = 0; }, [filters, tab]);
  useLayoutEffect(() => {
    if (open && results.current) {
      const list = results.current;
      const choices = list.querySelector<HTMLElement>('.catalog-variants');
      const heading = list.querySelector<HTMLElement>('.catalog-head');
      if (choices && heading) {
        const title = choices.previousElementSibling as HTMLElement;
        list.scrollTop += title.getBoundingClientRect().top - heading.getBoundingClientRect().bottom;
      }
    }
  }, [open]);

  function change(delta: Partial<Filters>, keepPanel = false) {
    const next = { ...filters, ...delta };
    if (next.source && !allSources.some(v => v.source === next.source && accepts(v, next))) next.source = '';
    setFilters(next);
    setOpen('');
    setFocus('');
    if (!keepPanel) setPanel('');
  }

  function choose(row: Match, checked: boolean) {
    const choices = new Map(selected);
    const key = masterId(row.item);
    if (checked) {
      choices.set(key, { item: row.item, wording: row.wording, id: row.wording.key });
      // Clearing a code search keeps the selected source visible in the combined results.
      const original = data.favorites.find(f => f.key === row.wording.key)?.descriptionKey ?? row.wording.key;
      setPreferred(previous => new Map(previous).set(key, original));
    } else choices.delete(key);
    setSelected(choices);
    setFocus(row.item.key);
    setOpen('');
    if (!choices.size) setBasket(false);
  }

  function changeWording(row: Match, wording: Wording) {
    const delta: Partial<Filters> = {};
    if (filters.source && filters.source !== wording.source) delta.source = '';
    if (filters.country && filters.country !== wording.country) delta.country = '';
    if (filters.edition && filters.edition !== wording.edition) delta.edition = '';
    if (row.exactCode || (filters.query && !searchCatalogue([row.item], { ...filters, ...delta }, preferred).length)) delta.query = '';
    change(delta);
    if (picked(row.item)) choose({ ...row, wording }, true);
    else setPreferred(new Map(preferred).set(row.item.key, wording.key));
    setFocus(row.item.key);
  }

  function toggleSource(item: Entry) {
    setPanel('');
    setFocus(item.key);
    setOpen(open === item.key ? '' : item.key);
  }

  function star(row: Match) {
    const favorite = existing(row.item);
    if (favorite) {
      // A checked snapshot must not outlive removal of its saved price.
      if (picked(row.item)?.id === favorite.key) choose(row, false);
      send('unpin', favorite.key);
    } else send('pin', row.wording.key);
  }

  function renderRow(row: Match) {
    const { item, wording } = row;
    const expanded = open === item.key;
    const favorite = existing(item);
    const preview = () => { setFocus(item.key); setOpen(''); };
    return <Fragment key={item.key}>
      <div className="catalog-line" data-current={current === row || undefined}>
        <label className="catalog-check"><input type="checkbox" aria-label={'Select ' + wording.code}
          checked={Boolean(picked(item))} onChange={e => choose(row, e.target.checked)} /></label>
        <button className="catalog-code" onClick={preview} aria-label={'Preview ' + wording.code}>{wording.code}</button>
        <button className="catalog-description" onClick={preview}><bdi dir="auto">{wording.text}</bdi>
          {different(row) && <small>Selected · {picked(item)?.wording.code}</small>}
          {tab === 'Favorites' && <small>{saved(item)?.rate} / {item.unit}</small>}
        </button>
        <span className="catalog-unit">{item.unit}</span>
        {item.variants.length > 1 ? <button className="button catalog-source" data-kind="quiet" aria-expanded={expanded}
          aria-label={'Description source for ' + item.key + ', ' + wording.source} onClick={() => toggleSource(item)}>
          <span>{wording.source}{item.variants[0] === wording && ' · ' + (item.variants.length - 1)}</span>
          <Icon name="chevron-down" /></button> : <span>{wording.source}</span>}
        <button className="button catalog-star" data-kind="icon" aria-label={'Favorite ' + wording.code}
          aria-pressed={Boolean(favorite)} onClick={() => star(row)}><SymbolIcon name="star" /></button>
      </div>
      {expanded && <div className="catalog-variants">
        <div className="catalog-between"><strong>Use description from</strong><span>{item.key}</span></div>
        {item.variants.map(v => <button key={v.key} aria-pressed={v === wording} onClick={() => changeWording(row, v)}>
          <span>{v === wording && <Icon name="check" />}</span>
          <span>{v.source}<small>{v.edition}</small></span><span>{v.code}</span><bdi dir="auto">{v.text}</bdi>
        </button>)}
      </div>}
    </Fragment>;
  }

  return <dialog ref={dialog} className="card catalog-picker" aria-labelledby="catalog-title"
    onCancel={e => {
      if (open || panel || basket) {
        e.preventDefault();
        if (open) setOpen(''); else if (panel) setPanel(''); else setBasket(false);
        input.current?.focus();
      } else close();
    }}>
    <h2 id="catalog-title">Add item<span>Pricing <strong>{data.pricing}</strong></span></h2>
    <div className="catalog-content">
      <div className="catalog-tools">
        <div className="catalog-search">
          <div className="input" data-kind="quiet">
            <Icon name="search" />
            <input ref={input} value={filters.query} autoComplete="off" dir="auto" aria-label="Search by code or description"
              placeholder="Search by code or description" onChange={e => change({ query: e.target.value })}
              onKeyDown={e => {
                if (e.key === 'Enter' && rows.length === 1 && !e.nativeEvent.isComposing) choose(rows[0], true);
              }} />
            {filters.query && <button className="button" data-kind="icon" aria-label="Clear search"
              onClick={() => { change({ query: '' }); input.current?.focus(); }}><Icon name="x" /></button>}
          </div>
          <button className="button" aria-expanded={panel === 'filters'} onClick={() => {
            setOpen(''); setPanel(panel === 'filters' ? '' : 'filters');
          }}><SymbolIcon name="filters" />Filters{advanced > 0 && ' · ' + advanced}</button>
        </div>
        <div className="catalog-quick">
          <PickFilter name="Description source" all="All sources" value={filters.source}
            options={unique(allSources.filter(v => accepts(v, filters)).map(v => v.source))}
            change={source => change({ source })} />
          <button className="button" aria-expanded={panel === 'tree'} onClick={() => {
            setOpen(''); setPanel(panel === 'tree' ? '' : 'tree');
          }}><SymbolIcon name="tree" />{filters.category || 'All categories'}<Icon name="chevron-down" /></button>
          {(advanced > 0 || filters.source || filters.category) && <button className="button" data-kind="quiet"
            onClick={() => change({ ...emptyFilters, query: filters.query })}>Clear filters</button>}
        </div>
        {panel === 'filters' && <div className="catalog-filters">
          <label>Source country<PickFilter name="Source country" all="All countries" value={filters.country}
            options={unique(allSources.map(v => v.country))} change={country => change({ country }, true)} /></label>
          <label>Unit<PickFilter name="Unit" all="All units" value={filters.unit}
            options={unique(catalogue.map(i => i.unit))} change={unit => change({ unit }, true)} /></label>
          <label>Source edition<PickFilter name="Source edition" all="All editions" value={filters.edition}
            options={unique(allSources.map(v => v.edition)).sort().reverse()} change={edition => change({ edition }, true)} /></label>
        </div>}
        {panel === 'tree' && <div className="catalog-categories">
          <button className="button" data-kind="quiet" onClick={() => change({ category: '', query: '' })}>All categories</button>
          <Categories paths={catalogue.map(i => i.path)} selected={filters.category} choose={category => change({ category, query: '' })} />
        </div>}
        <div className="catalog-between">
          <div className="catalog-tabs" role="group" aria-label="Item lists">
            {(['All items', 'Favorites', 'Recent'] as Tab[]).map(name => <button key={name} className="button"
              data-kind={tab === name ? undefined : 'quiet'} aria-pressed={tab === name}
              onClick={() => { setTab(name); change({ query: '' }); }}>
              {name === 'Favorites' && <SymbolIcon name="star" />}{name === 'Recent' && <SymbolIcon name="recent" />}{name}
            </button>)}
          </div>
          <span aria-live="polite">{rows.length} {rows.length === 1 ? 'result' : 'results'}</span>
        </div>
      </div>
      <div className="catalog-results" ref={results}>
        <div className="catalog-line catalog-head"><span /><span>Code</span><span>Description</span>
          <span className="catalog-unit">Unit</span><span>Source</span><span /></div>
        {rows.map(renderRow)}
        {!rows.length && <div className="catalog-empty">
          {tab === 'Favorites' && !pinned.length ? 'No favorites yet' : tab === 'Recent' && !recent.size ? 'No recent items' : 'No matching items'}
          <button className="button" onClick={() => { setTab('All items'); change(emptyFilters); }}>Show all items</button>
        </div>}
      </div>
      {current && <section className="catalog-scope">
        <div className="catalog-between"><strong>Scope of work <small>{saved(current.item)?.master ?? (tab === 'Favorites' ? current.wording.code : current.item.key)}</small></strong>
          <span>{current.item.measurement} · {current.item.unit}</span></div>
        <div className="catalog-coverage">
          <div><Icon name="check" /><strong>Included</strong><span>{current.item.included}</span></div>
          <div><Icon name="x" /><strong>Excluded</strong><span>{current.item.excluded}</span></div>
        </div>
        {current.item.variants.length > 1 && <div className="catalog-link">Description
          <button className="button" data-kind="quiet" onClick={() => toggleSource(current.item)}>
            {current.wording.source} · {current.wording.code}<Icon name="chevron-down" /></button>
          · {current.item.variants.length - 1} linked sources
        </div>}
        {different(current) && <div className="catalog-link">In selection · {picked(current.item)?.wording.code}
          <button className="button" data-kind="quiet" onClick={() => choose(current, true)}>Use {current.wording.code} instead</button></div>}
      </section>}
    </div>
    {basket && selected.size > 0 && <div className="catalog-basket">
      <strong>Selected items</strong>
      {[...selected].map(([key, { wording, item }]) => <div className="catalog-chosen" key={key}>
        <span>{wording.code}</span><span>{wording.source} · {item.unit}</span><bdi dir="auto">{wording.text}</bdi>
        <button className="button" data-kind="icon" aria-label={'Remove ' + wording.code} onClick={() => {
          const next = new Map(selected); next.delete(key); setSelected(next); if (!next.size) setBasket(false);
        }}><Icon name="x" /></button>
      </div>)}
    </div>}
    <div className="card-answers">
      <button className="button catalog-total" data-kind="quiet" disabled={!selected.size} aria-expanded={basket}
        onClick={() => setBasket(!basket)}>{selected.size} {selected.size === 1 ? 'item' : 'items'} selected
        {selected.size > 0 && <Icon name="chevron-down" />}</button>
      <button className="button" onClick={close}>Cancel</button>
      <button className="button" data-kind="main" disabled={!selected.size} onClick={() => {
        send('add', '', { ids: [...selected.values()].map(v => v.id).join('|') }); close();
      }}>{selected.size > 1 ? 'Add ' + selected.size + ' items' : 'Add item'}</button>
    </div>
  </dialog>;
}
