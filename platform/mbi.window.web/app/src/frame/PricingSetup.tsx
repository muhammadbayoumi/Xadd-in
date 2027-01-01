import { useLayoutEffect, useRef, useState } from 'react';
import { Icon, Picture } from '../Icon';
import { post } from '../host';
import type { FrameToPage } from './messages';
import './pricingSetup.css';

type Start = NonNullable<NonNullable<FrameToPage['frame']['page']>['start']>;
type Form = NonNullable<Start['setup']>;
const names: Record<string, string> = {
  EGP: 'Egyptian pound', SAR: 'Saudi riyal', AED: 'UAE dirham', USD: 'US dollar', EUR: 'Euro',
};

// The host checks each change against the current pricing data. The view owns focus and disclosure only.
export function PricingSetup({ form: { values: v, choices, session } }: { form: Form }) {
  const dialog = useRef<HTMLDialogElement>(null);
  const [advanced, expand] = useState(false);
  const specific = v.mode === 'Specific date';
  const change = (field: string, value: string) => post('projectSetup', { session, action: 'change', field, value });
  const cancel = () => post('projectSetup', { session, action: 'cancel' });
  useLayoutEffect(() => {
    const d = dialog.current!;
    const trigger = document.querySelector<HTMLButtonElement>('.project-welcome .welcome-actions > button');
    d.showModal();
    d.querySelector('select')?.focus({ preventScroll: true });
    return () => { d.close(); trigger?.focus({ preventScroll: true }); };
  }, []);
  useLayoutEffect(() => {
    if (specific) dialog.current?.querySelector<HTMLInputElement>('input[type=date]')?.focus();
  }, [specific]);
  useLayoutEffect(() => {
    const body = dialog.current?.querySelector('.setup-body');
    if (body) body.scrollTop = advanced ? body.scrollHeight : 0;
  }, [advanced]);

  function select(field: string, label: string) {
    return <label className="setup-field">{label}<span className="setup-input">
      <select value={v[field]} onChange={e => change(field, e.currentTarget.value)}>
        {!v[field] && <option disabled value="">Select a city</option>}
        {choices[field].map(s => <option key={s} value={s}>{field === 'currency' && names[s] ? s + ' · ' + names[s] : s}</option>)}
      </select><Icon name="chevron-down" />
    </span></label>;
  }

  // Keep the native editing buffer intact when a validation reply arrives between two digits.
  function number(field: string, label: string, min = 0, step = .01) {
    return <label className="setup-field">{label}<span className="setup-input">
      <input type="number" name={field} required min={min} max={min ? 24 : undefined} step={step}
        aria-label={label + (min ? '' : ' (%)')} defaultValue={v[field]} onChange={e => change(field, e.currentTarget.value)} />
      {!min && <span aria-hidden="true">%</span>}
    </span></label>;
  }

  return <dialog className="card pricing-setup" ref={dialog} aria-labelledby="setup-title"
    onCancel={e => { e.preventDefault(); cancel(); }}>
    <form onSubmit={e => { e.preventDefault(); if (v.ready === 'yes') post('projectSetup', { session, action: 'continue' }); }}>
      <div className="setup-body">
        <header><span><Picture parts={[{ tag: 'path', fields: { d: 'M13.5 2 3 14h8l-.5 8L21 10h-8Z' } }]} />Quick Price</span>
          <button className="button" type="button" data-kind="icon" aria-label="Close pricing setup" onClick={cancel}><Icon name="x" /></button>
        </header>
        <h2 id="setup-title">Pricing Setup</h2>
        <div className="setup-market">
          {select('country', 'Country')}
          {select('currency', 'Currency')}
          {select('location', 'Location')}
          <div className="setup-field">
            <div className="setup-date">Pricing date{!specific && <small>{v.today}</small>}</div>
            <div className="setup-modes" role="group" aria-label="Pricing date">
              {['Today', 'Specific date'].map(mode => <button className="button" type="button" key={mode}
                aria-pressed={v.mode === mode} onClick={() => v.mode !== mode && change('mode', mode)}>{mode}</button>)}
            </div>
            {specific && <input type="date" aria-label="Specific pricing date" required max={v.yesterday}
              defaultValue={v.date} onChange={e => change('date', e.currentTarget.value)} />}
          </div>
        </div>
        <div className="setup-status" data-state={v.state}>
          <div role="status" aria-atomic="true">
            <Icon name={v.state === 'ok' ? 'circle-check' : 'triangle-alert'} />
            <div><strong>{v.status}</strong>{v.updated && <span> · {v.updated}</span>}{v.fx && <div>{v.fx}</div>}</div>
          </div>
          {v.state === 'warning' && <label><input type="checkbox" checked={v.consent === 'yes'}
            onChange={e => change('consent', e.currentTarget.checked ? 'yes' : 'no')} />Use the national average for this estimate</label>}
        </div>
        <div className="setup-source">
          {select('source', 'Item description source')}
          <small>{v.source === choices.source[0] ? 'Search all five sources. You can change this in Add item.' :
            'Default for Add item only. Pricing still uses rates from ' + v.country + '.'}</small>
        </div>
        <button className="button setup-advanced" data-kind="quiet" type="button" aria-controls="setup-extra"
          aria-expanded={advanced} onClick={() => expand(!advanced)}>
          <Picture parts={[{ tag: 'path', fields: { d: 'M3 7h4m4 0h10M3 17h10m4 0h4M7 7a2 2 0 1 0 4 0 2 2 0 0 0-4 0M13 17a2 2 0 1 0 4 0 2 2 0 0 0-4 0' } }]} />
          Advanced settings{!advanced && v.custom === 'yes' && <small>Custom</small>}
          <Icon name="chevron-down" />
        </button>
        <div id="setup-extra" hidden={!advanced}>
          <div className="setup-work">
            {number('hours', 'Hours per shift', .5, .5)}{number('shifts', 'Shifts per day', 1, 1)}
            {select('site', 'Site conditions')}
          </div>
          <div className="setup-costs">
            {number('transport', 'Transport')}{number('overhead', 'Overhead')}{number('profit', 'Profit')}{number('tax', 'Tax')}
          </div>
          <small>{v.daily && v.daily + ' · '}Site conditions and percentages are saved separately from direct cost.</small>
        </div>
        {v.workError && <div className="setup-error" role="alert">{v.workError}</div>}
      </div>
      <footer>
        <span><Picture parts={[{ tag: 'path', fields: { d: 'M4 5a8 3 0 1 0 16 0 8 3 0 1 0-16 0v14c0 4 16 4 16 0V5M4 12c0 4 16 4 16 0' } }]} />Sample data</span>
        <button type="button" className="button" onClick={cancel}>Cancel</button>
        <button type="submit" className="button" data-kind="main" aria-disabled={v.ready !== 'yes' || undefined}>
          Continue<Icon name="arrow-left" />
        </button>
      </footer>
    </form>
  </dialog>;
}
