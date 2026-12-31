import { useState } from 'react';
import { clientApi } from '../../api/charter';
import type { CharterQuotation } from '../../api/charter';
import { useAlert } from '../../context/AlertContext';
import { formatApiError } from '../../utils/formatApiError';
import { Modal, money } from './ui';

/** The client answers a quotation with their own price; the owner and the administrators are notified. */
const CounterOfferModal: React.FC<{ q: CharterQuotation; onClose: () => void; onDone: () => void }> = ({ q, onClose, onDone }) => {
  const alert = useAlert();
  const [f, setF] = useState({ daily: String(q.costs.dailyRate), mob: String(q.costs.mobilizationCost), demob: String(q.costs.demobilizationCost), notes: '' });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const set = (k: keyof typeof f, v: string) => { setF((p) => ({ ...p, [k]: v })); };
  const cur = q.costs.currency;
  const total = Number(f.daily || 0) * q.costs.durationDays + Number(f.mob || 0) + Number(f.demob || 0);
  const same = Math.abs(total - q.costs.estimatedTotalCost) < 0.005;

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true); setError(null);
    try {
      await clientApi.counter(q.id, { dailyRate: Number(f.daily), mobilizationCost: Number(f.mob || 0), demobilizationCost: Number(f.demob || 0), notes: f.notes.trim() || undefined });
      alert.success(`Your offer was sent to ${q.companyName ?? 'the company'}.`);
      onDone();
    } catch (err) { setError(formatApiError(err)); } finally { setBusy(false); }
  };

  return (
    <Modal title={`Counter-offer · ${q.vessel?.name ?? q.requestReference}`} onClose={onClose} footer={<>
      <button type="button" className="ch-btn ghost" onClick={onClose}>Cancel</button>
      <button type="submit" form="counter-form" className="ch-btn primary" disabled={busy || same}>{busy ? 'Sending…' : 'Send offer'}</button></>}>
      <p className="ch-muted" style={{ marginBottom: 14 }}>Change the prices to what you want to pay. The company can agree, quote again or decline. You can&apos;t accept the current quotation while it is considering your offer.</p>
      <form id="counter-form" className="ch-form-grid" onSubmit={(e) => void submit(e)}>
        <label className="ch-field full"><span>Your daily rate ({cur}) *</span><input className="ch-input" type="number" required min={0.01} step="0.01" value={f.daily} onChange={(e) => { set('daily', e.target.value); }} /></label>
        <label className="ch-field"><span>Mobilization ({cur})</span><input className="ch-input" type="number" min={0} step="0.01" value={f.mob} onChange={(e) => { set('mob', e.target.value); }} /></label>
        <label className="ch-field"><span>Demobilization ({cur})</span><input className="ch-input" type="number" min={0} step="0.01" value={f.demob} onChange={(e) => { set('demob', e.target.value); }} /></label>
        <label className="ch-field full"><span>Notes to the company (optional)</span><textarea className="ch-input" maxLength={2000} value={f.notes} onChange={(e) => { set('notes', e.target.value); }} /></label>
        <dl className="ch-costs full" style={{ gridColumn: '1 / -1' }}>
          <div><dt>Company&apos;s quotation</dt><dd>{money(q.costs.estimatedTotalCost, cur)}</dd></div>
          <div className="total"><dt>Your offer ({q.costs.durationDays} days)</dt><dd>{money(total, cur)}</dd></div>
        </dl>
        {error && <div className="ch-alert full" role="alert"><i className="ri-error-warning-line" /> {error}</div>}
      </form>
    </Modal>
  );
};

export default CounterOfferModal;
