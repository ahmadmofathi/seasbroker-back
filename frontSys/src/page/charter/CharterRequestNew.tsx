import { useState } from 'react';
import { Link, useLocation, useNavigate } from 'react-router';
import { clientApi } from '../../api/charter';
import type { SearchCriteria } from '../../api/charter';
import { emptyCriteria, isComplete, useCharterConfig } from '../../component/Charter/SearchPanel';
import AddAccountType from '../../component/Charter/AddAccountType';
import { todayIso } from '../../component/Charter/ui';
import { useAlert } from '../../context/AlertContext';
import { useCharterAuth } from '../../context/CharterAuthContext';
import { formatApiError } from '../../utils/formatApiError';

const CharterRequestNew: React.FC = () => {
  const { config } = useCharterConfig();
  const { user, hasRole } = useCharterAuth();
  const alert = useAlert();
  const navigate = useNavigate();
  const location = useLocation();
  const preset = (location.state as { criteria?: Partial<SearchCriteria> } | null)?.criteria;

  const [c, setC] = useState<SearchCriteria>({ ...emptyCriteria(), ...preset });
  const [extra, setExtra] = useState('');
  const [busy, setBusy] = useState<'draft' | 'submit' | null>(null);
  const [error, setError] = useState<string | null>(null);
  const set = <K extends keyof SearchCriteria>(k: K, v: SearchCriteria[K]) => { setC((p) => ({ ...p, [k]: v })); };

  if (user && !hasRole('Client')) return <AddAccountType type="Client" />;
  if (!user) {
    return (
      <section className="ch-wrap" style={{ padding: '40px 0' }}>
        <div className="ch-form-card" style={{ maxWidth: 560, margin: '0 auto', textAlign: 'center' }}>
          <h1 style={{ fontSize: '1.6rem' }}>Create a charter request</h1>
          <p className="ch-muted" style={{ margin: '10px 0 22px' }}>
            Sign in or create an account to request a quote.
          </p>
          <div style={{ display: 'flex', gap: 10, justifyContent: 'center', flexWrap: 'wrap' }}>
            <Link className="ch-btn primary" to="/charter/signin" state={{ from: '/charter/request/new' }}>Sign in</Link>
            <Link className="ch-btn ghost" to="/charter/signup" state={{ from: '/charter/request/new' }}>Create account</Link>
          </div>
        </div>
      </section>
    );
  }

  const send = async (submit: boolean) => {
    setBusy(submit ? 'submit' : 'draft');
    setError(null);
    try {
      const r = await clientApi.createRequest({ ...c, additionalRequirements: extra.trim() || undefined, submit });
      alert.success(submit ? `Request ${r.referenceNumber} submitted.` : `Draft ${r.referenceNumber} saved.`);
      void navigate(`/charter/requests/${r.id}`);
    } catch (e) {
      setError(formatApiError(e));
    } finally {
      setBusy(null);
    }
  };

  return (
    <section className="ch-section">
      <div className="ch-wrap" style={{ maxWidth: 820 }}>
        <p className="ch-eyebrow">New request</p>
        <h1 style={{ fontSize: '1.9rem', marginBottom: 20 }}>Create a charter request</h1>

        <form className="ch-form-card" onSubmit={(e) => { e.preventDefault(); void send(true); }}>
          <div className="ch-form-grid">
            <label className="ch-field"><span>Area / operating location *</span>
              <select className="ch-input" required value={c.area} onChange={(e) => { set('area', e.target.value); }}>
                <option value="">Select area…</option>
                {config?.areas.map((a) => <option key={a.name}>{a.name}</option>)}
              </select></label>
            <label className="ch-field"><span>Vessel type</span>
              <select className="ch-input" value={c.vesselType} onChange={(e) => { set('vesselType', e.target.value); }}>
                <option value="Any">Any</option>{config?.vesselTypes.map((t) => <option key={t}>{t}</option>)}
              </select></label>
            <label className="ch-field"><span>Required duration (days) *</span>
              <input className="ch-input" type="number" required min={1} max={365} step={1} value={c.durationDays || ''} onChange={(e) => { set('durationDays', Number(e.target.value)); }} />
              <small>Between 1 and 365 days.</small></label>
            <label className="ch-field"><span>Required capacity / tonnage (t) (optional)</span>
              <input className="ch-input" type="number" min={0} step="any" value={c.requiredCapacity || ''} onChange={(e) => { set('requiredCapacity', Number(e.target.value)); }} />
              <small>Leave empty for any tonnage. Otherwise smaller vessels are not proposed.</small></label>
            <label className="ch-field"><span>Expected start date *</span>
              <input className="ch-input" type="date" required min={todayIso()} value={c.startDate} onChange={(e) => { set('startDate', e.target.value); }} /></label>
            <div />
            <label className="ch-field full"><span>Additional requirements (optional)</span>
              <textarea className="ch-input" maxLength={2000} value={extra} onChange={(e) => { setExtra(e.target.value); }} placeholder="Deck cargo, bollard pull, crew, certifications…" />
              <small>{extra.length}/2000</small></label>
          </div>

          {error && <div className="ch-alert" role="alert"><i className="ri-error-warning-line" /> {error}</div>}

          <div style={{ display: 'flex', gap: 12, marginTop: 22, flexWrap: 'wrap' }}>
            <button type="submit" className="ch-btn primary lg" disabled={!isComplete(c) || busy !== null}>
              {busy === 'submit' ? 'Submitting…' : 'Match'}
            </button>
            <button type="button" className="ch-btn ghost lg" disabled={!isComplete(c) || busy !== null} onClick={() => void send(false)}>
              {busy === 'draft' ? 'Saving…' : 'Save as draft'}
            </button>
          </div>
        </form>
      </div>
    </section>
  );
};

export default CharterRequestNew;
