import { useEffect, useState } from 'react';
import { publicApi } from '../../api/charter';
import type { CharterConfig, SearchCriteria } from '../../api/charter';
import { todayIso } from './ui';

let cached: Promise<CharterConfig> | null = null;

/** Configuration (areas, currency, ...) rarely changes, so one request per page load is enough. */
export function useCharterConfig(): { config: CharterConfig | null; error: boolean } {
  const [config, setConfig] = useState<CharterConfig | null>(null);
  const [error, setError] = useState(false);

  useEffect(() => {
    cached ??= publicApi.config();
    let alive = true;
    cached.then((c) => alive && setConfig(c)).catch(() => { cached = null; if (alive) setError(true); });
    return () => { alive = false; };
  }, []);

  return { config, error };
}

export const DURATIONS = [1, 3, 5, 7, 10, 14, 21, 30, 45, 60, 90, 120, 180, 365];
export const CAPACITIES = [50, 100, 250, 500, 750, 1000, 1500, 2000, 3000, 5000, 10000];

export const emptyCriteria = (): SearchCriteria => ({
  area: '', vesselType: 'Any', durationDays: 0, requiredCapacity: 0, startDate: '',
});

export function isComplete(c: SearchCriteria): boolean {
  return !!c.area && c.durationDays > 0 && c.requiredCapacity > 0 && !!c.startDate;
}

interface Props {
  value: SearchCriteria;
  onChange: (c: SearchCriteria) => void;
  onSubmit: () => void;
  busy?: boolean;
  submitLabel?: string;
}

/** Structured search: every field is a dropdown or date picker, no free text. */
const SearchPanel: React.FC<Props> = ({ value, onChange, onSubmit, busy, submitLabel = 'Find Matches' }) => {
  const { config } = useCharterConfig();
  const set = <K extends keyof SearchCriteria>(k: K, v: SearchCriteria[K]) => { onChange({ ...value, [k]: v }); };

  return (
    <form className="ch-search" onSubmit={(e) => { e.preventDefault(); onSubmit(); }} aria-label="Vessel search">
      <div className="ch-search-grid">
        <label className="ch-field">
          <span>Area</span>
          <select className="ch-input" required value={value.area} onChange={(e) => { set('area', e.target.value); }}>
            <option value="">Select area…</option>
            {config?.areas.map((a) => <option key={a.name} value={a.name}>{a.name}</option>)}
          </select>
        </label>
        <label className="ch-field">
          <span>Duration (days)</span>
          <select className="ch-input" required value={value.durationDays || ''} onChange={(e) => { set('durationDays', Number(e.target.value)); }}>
            <option value="">Select…</option>
            {DURATIONS.map((d) => <option key={d} value={d}>{d} {d === 1 ? 'day' : 'days'}</option>)}
          </select>
        </label>
        <label className="ch-field">
          <span>Capacity / tonnage</span>
          <select className="ch-input" required value={value.requiredCapacity || ''} onChange={(e) => { set('requiredCapacity', Number(e.target.value)); }}>
            <option value="">Select…</option>
            {CAPACITIES.map((c) => <option key={c} value={c}>{c.toLocaleString()} t or more</option>)}
          </select>
        </label>
        <label className="ch-field">
          <span>Vessel type</span>
          <select className="ch-input" value={value.vesselType} onChange={(e) => { set('vesselType', e.target.value); }}>
            <option value="Any">Any</option>
            <option value="Supply Boat">Supply Boat</option>
            <option value="Tugboat">Tugboat</option>
          </select>
        </label>
        <label className="ch-field">
          <span>Expected start date</span>
          <input className="ch-input" type="date" required min={todayIso()} value={value.startDate} onChange={(e) => { set('startDate', e.target.value); }} />
        </label>
        <button type="submit" className="ch-btn primary lg" disabled={busy || !isComplete(value)}>
          <i className="ri-search-line" /> {busy ? 'Searching…' : submitLabel}
        </button>
      </div>
    </form>
  );
};

export default SearchPanel;
