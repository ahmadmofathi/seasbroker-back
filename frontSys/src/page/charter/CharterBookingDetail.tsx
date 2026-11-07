import { useState } from 'react';
import { Link, useParams } from 'react-router';
import { clientApi, companyApi } from '../../api/charter';
import { useCharterConfig } from '../../component/Charter/SearchPanel';
import { CostTable, ErrorBox, Loading, Modal, StatusBadge, VesselImage, dateTime, day, lastDay, money, useLoad } from '../../component/Charter/ui';
import { useAlert } from '../../context/AlertContext';
import { formatApiError } from '../../utils/formatApiError';

const FLOW = ['PendingConfirmation', 'Confirmed', 'InProgress', 'Completed'];
const LABEL: Record<string, string> = { PendingConfirmation: 'Pending confirmation', InProgress: 'In progress' };

/** Booking details for the client (own bookings) or the company (its vessels' bookings). */
const CharterBookingDetail: React.FC<{ as: 'client' | 'company' }> = ({ as }) => {
  const { id = '' } = useParams();
  const alert = useAlert();
  const { config } = useCharterConfig();
  const { data: b, error, loading, reload } = useLoad(() => (as === 'client' ? clientApi.booking(id) : companyApi.booking(id)), [id, as]);
  const [busy, setBusy] = useState(false);
  const [cancelling, setCancelling] = useState(false);
  const [reason, setReason] = useState('');

  if (loading && !b) return <section className="ch-section"><div className="ch-wrap"><Loading /></div></section>;
  if (!b) return <section className="ch-section"><div className="ch-wrap"><ErrorBox message={error ?? 'Booking not found.'} /></div></section>;

  const back = as === 'client' ? '/charter/my-requests' : '/charter/company';
  const stage = FLOW.indexOf(b.status);
  const canCancel = b.status === 'PendingConfirmation' || b.status === 'Confirmed';
  const rules = config?.cancellationRules;
  const daysLeft = Math.ceil((new Date(`${b.startDate.slice(0, 10)}T00:00:00Z`).getTime() - Date.now()) / 86_400_000);
  const lateFee = as === 'client' && rules && daysLeft < rules.freeDaysBeforeStart ? (b.estimatedTotalCost * rules.lateFeePercent) / 100 : 0;

  const act = async (action: 'confirm' | 'start' | 'complete' | 'cancel') => {
    setBusy(true);
    try {
      if (as === 'client') await clientApi.cancelBooking(b.id, reason || undefined);
      else await companyApi.bookingAction(b.id, action, reason || undefined);
      alert.success(action === 'cancel' ? 'Booking cancelled.' : `Booking ${action === 'confirm' ? 'confirmed' : action === 'start' ? 'started' : 'completed'}.`);
      setCancelling(false);
      await reload();
    } catch (e) {
      alert.error(formatApiError(e));
    } finally { setBusy(false); }
  };

  return (
    <section className="ch-section">
      <div className="ch-wrap">
        <p className="ch-muted"><Link to={back}>{as === 'client' ? 'My requests' : 'Company'}</Link> / {b.referenceNumber}</p>
        <div className="ch-section-head" style={{ marginTop: 12 }}>
          <div>
            <p className="ch-eyebrow">Booking</p>
            <h2>{b.referenceNumber} <StatusBadge status={b.status} /></h2>
            <p>Request {b.requestReference}</p>
          </div>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
            {as === 'company' && b.status === 'PendingConfirmation' && <button className="ch-btn primary" disabled={busy} onClick={() => void act('confirm')}>Confirm booking</button>}
            {as === 'company' && b.status === 'Confirmed' && <button className="ch-btn primary" disabled={busy} onClick={() => void act('start')}>Start charter</button>}
            {as === 'company' && b.status === 'InProgress' && <button className="ch-btn primary" disabled={busy} onClick={() => void act('complete')}>Mark completed</button>}
            {canCancel && <button className="ch-btn danger" disabled={busy} onClick={() => { setCancelling(true); }}>Cancel booking</button>}
          </div>
        </div>

        {b.status === 'Cancelled'
          ? <div className="ch-note"><strong>Cancelled</strong> {dateTime(b.cancelledAt)}{b.cancellationReason ? ` — ${b.cancellationReason}` : ''}.
              {b.cancellationFee != null && b.cancellationFee > 0 && <> Cancellation fee: <strong>{money(b.cancellationFee, b.currency)}</strong>.</>}</div>
          : <ol className="ch-timeline" aria-label="Booking progress">
              {FLOW.map((s, i) => <li key={s} className={i < stage ? 'done' : i === stage ? 'now' : ''}>{LABEL[s] ?? s}</li>)}
            </ol>}

        <div className="ch-detail" style={{ marginTop: 24 }}>
          <div className="ch-panel">
            <h3>Charter</h3>
            <dl className="ch-facts">
              <div><dt>Vessel</dt><dd>{b.vessel?.name}</dd></div>
              <div><dt>Type · capacity</dt><dd>{b.vessel?.vesselType} · {b.vessel?.capacity.toLocaleString()} t</dd></div>
              <div><dt>Company</dt><dd>{b.companyName}</dd></div>
              <div><dt>Client</dt><dd>{b.clientName ?? '—'}</dd></div>
              <div><dt>Start</dt><dd>{day(b.startDate)}</dd></div>
              <div><dt>End (last day)</dt><dd>{lastDay(b.endDate)}</dd></div>
              <div><dt>Operating area</dt><dd>{b.vessel?.operatingArea ?? '—'}</dd></div>
              <div><dt>Created</dt><dd>{dateTime(b.created)}</dd></div>
            </dl>
            {b.vessel && <div style={{ marginTop: 18 }}><VesselImage vessel={b.vessel} className="ch-hero-img" /></div>}
          </div>
          <aside className="ch-panel" style={{ alignSelf: 'start' }}>
            <h3>Cost breakdown</h3>
            {b.costs ? <CostTable costs={b.costs} /> : <p className="ch-muted">Total {money(b.estimatedTotalCost, b.currency)}</p>}
            {rules && canCancel && <p className="ch-muted" style={{ marginTop: 14 }}>Cancellation: free up to {rules.freeDaysBeforeStart} days before start, then {rules.lateFeePercent}% of the total.</p>}
          </aside>
        </div>

        {cancelling && (
          <Modal title="Cancel this booking?" onClose={() => { setCancelling(false); }} footer={
            <>
              <button className="ch-btn ghost" onClick={() => { setCancelling(false); }}>Keep booking</button>
              <button className="ch-btn danger" disabled={busy} onClick={() => void act('cancel')}>{busy ? 'Cancelling…' : 'Cancel booking'}</button>
            </>
          }>
            {as === 'client'
              ? lateFee > 0
                ? <div className="ch-note" style={{ marginBottom: 14 }}>The start date is within the free-cancellation window. A fee of <strong>{money(lateFee, b.currency)}</strong> ({rules?.lateFeePercent}%) will apply.</div>
                : <p className="ch-muted" style={{ marginBottom: 14 }}>No cancellation fee applies.</p>
              : <p className="ch-muted" style={{ marginBottom: 14 }}>The client will be notified and can choose another vessel. No fee is charged to the client.</p>}
            <label className="ch-field"><span>Reason (optional)</span>
              <textarea className="ch-input" maxLength={1000} value={reason} onChange={(e) => { setReason(e.target.value); }} /></label>
          </Modal>
        )}
      </div>
    </section>
  );
};

export default CharterBookingDetail;
