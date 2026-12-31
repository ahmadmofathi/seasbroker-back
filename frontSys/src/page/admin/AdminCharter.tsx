import { countryName } from '../../data/countries';
import { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router';
import { adminCharterApi } from '../../api/charter';
import type { CharterBooking, CharterCompany, CharterRequest, CharterVessel } from '../../api/charter';
import AdminModal from '../../component/admin/AdminModal';
import { StatusBadge, day, humanize, money, useLoad, tons } from '../../component/Charter/ui';
import { useAlert } from '../../context/AlertContext';
import { formatApiError } from '../../utils/formatApiError';
import '../../assets/css/charter.css';

type Tab = 'overview' | 'requests' | 'quotations' | 'bookings' | 'vessels' | 'companies' | 'matches';
const TABS: [Tab, string][] = [
  ['overview', 'Overview & reports'], ['requests', 'Requests'], ['quotations', 'Quotations'], ['bookings', 'Bookings'],
  ['vessels', 'Vessels'], ['companies', 'Companies'], ['matches', 'Matching results'],
];

const Loading = () => <div className="admin-loading"><span className="admin-spinner" /> Loading…</div>;
const Err = ({ m, retry }: { m: string; retry: () => void }) => <div className="admin-alert-error">{m} <button className="admin-btn-sm outline" onClick={retry}>Retry</button></div>;
const Empty = ({ t }: { t: string }) => <div className="admin-empty"><i className="ri-inbox-line" />{t}</div>;

function Pager({ page, pages, set }: { page: number; pages: number; set: (p: number) => void }) {
  if (pages <= 1) return null;
  return (
    <div className="ach-toolbar" style={{ justifyContent: 'center', margin: '14px 0' }}>
      <button className="admin-btn-sm outline" disabled={page <= 1} onClick={() => { set(page - 1); }}>‹ Prev</button>
      <span>Page {page} / {pages}</span>
      <button className="admin-btn-sm outline" disabled={page >= pages} onClick={() => { set(page + 1); }}>Next ›</button>
    </div>
  );
}

const AdminCharter: React.FC = () => {
  const [tab, setTab] = useState<Tab>('overview');
  // Notifications link here with ?tab=; it is used once and removed.
  const [params, setParams] = useSearchParams();
  useEffect(() => {
    const to = TABS.find(([k]) => k === params.get('tab'));
    if (!to) return;
    setTab(to[0]);
    setParams({}, { replace: true });
  }, [params, setParams]);
  return (
    <>
      <div className="ach-tabs" role="tablist">
        {TABS.map(([k, label]) => <button key={k} role="tab" aria-selected={tab === k} className={tab === k ? 'on' : ''} onClick={() => { setTab(k); }}>{label}</button>)}
      </div>
      {tab === 'overview' && <Overview />}
      {tab === 'requests' && <Requests />}
      {tab === 'quotations' && <Quotations />}
      {tab === 'bookings' && <Bookings />}
      {tab === 'vessels' && <Vessels />}
      {tab === 'companies' && <Companies />}
      {tab === 'matches' && <Matches />}
    </>
  );
};

/* ---------------------------------------------------------------- overview */

function Overview() {
  const { data: s, loading, error, reload } = useLoad(() => adminCharterApi.stats(), []);
  if (loading) return <Loading />;
  if (error || !s) return <Err m={error ?? 'No data'} retry={() => void reload()} />;

  const cards: [string, number | string, string, string][] = [
    ['Total registered vessels', s.totalVessels, 'ri-anchor-line', ''],
    ['Available vessels', s.availableVessels, 'ri-checkbox-circle-line', ''],
    ['Busy vessels', s.busyVessels, 'ri-time-line', ''],
    ['Active charter requests', s.activeRequests, 'ri-file-list-3-line', ''],
    ['Pending quotations', s.pendingQuotations, 'ri-mail-send-line', ''],
    ['Confirmed bookings', s.confirmedBookings, 'ri-ship-line', ''],
    ['Completed charters', s.completedCharters, 'ri-flag-line', ''],
    ['Awaiting vessel approval', s.pendingVesselApprovals, 'ri-shield-check-line', ''],
    ['Awaiting company approval', s.pendingCompanyApprovals, 'ri-building-line', ''],
  ];
  const bar = (rec: Record<string, number>) => {
    const max = Math.max(1, ...Object.values(rec));
    const entries = Object.entries(rec);
    return entries.length === 0 ? <Empty t="No data yet" /> : entries.map(([k, v]) => (
      <div className="ach-bar" key={k}><span>{humanize(k)}</span><i style={{ width: `${(v / max) * 60}%` }} /><b>{v}</b></div>
    ));
  };

  return (
    <>
      <div className="admin-stats-grid">
        {cards.map(([label, value, icon]) => (
          <div className="admin-stat-card" key={label}>
            <div className="admin-stat-icon"><i className={icon} /></div>
            <div><div className="admin-stat-value">{value}</div><div className="admin-stat-label">{label}</div></div>
          </div>
        ))}
      </div>
      <div className="admin-form-grid">
        <div className="admin-panel"><div className="admin-panel-header"><h3>Requests by status</h3></div><div className="admin-panel-body">{bar(s.requestsByStatus)}</div></div>
        <div className="admin-panel"><div className="admin-panel-header"><h3>Bookings by status</h3></div><div className="admin-panel-body">{bar(s.bookingsByStatus)}</div></div>
      </div>
      <div className="admin-panel" style={{ marginTop: 20 }}>
        <div className="admin-panel-header"><h3>Value report</h3></div>
        <div className="admin-panel-body">
          <p style={{ margin: 0 }}>Total value of non-cancelled bookings: <strong>{money(s.totalBookedValue, s.currency)}</strong></p>
          <p className="admin-empty" style={{ padding: '8px 0 0', textAlign: 'left' }}>Under maintenance: {s.underMaintenanceVessels} · Inactive: {s.inactiveVessels}. "Busy" counts vessels set busy plus vessels on a booking today; future bookings do not make a vessel busy.</p>
        </div>
      </div>
    </>
  );
}

/* ---------------------------------------------------------------- requests */

function Requests() {
  const alert = useAlert();
  const [page, setPage] = useState(1);
  const [status, setStatus] = useState('');
  const { data, loading, error, reload } = useLoad(() => adminCharterApi.requests(page, status || undefined), [page, status]);
  const [open, setOpen] = useState<CharterRequest | null>(null);

  const act = async (fn: () => Promise<unknown>, ok: string) => {
    try { await fn(); alert.success(ok); await reload(); setOpen(null); } catch (e) { alert.error(formatApiError(e)); }
  };
  const view = async (id: string) => { try { setOpen(await adminCharterApi.request(id)); } catch (e) { alert.error(formatApiError(e)); } };

  return (
    <div className="admin-panel">
      <div className="admin-panel-header"><h3>Charter requests</h3>
        <select className="admin-input" style={{ maxWidth: 200 }} value={status} onChange={(e) => { setStatus(e.target.value); setPage(1); }} aria-label="Status filter">
          <option value="">All statuses</option>{['Draft', 'Submitted', 'UnderReview', 'Matched', 'QuotationRequested', 'QuotationSent', 'Accepted', 'Rejected', 'Cancelled', 'Completed'].map((s) => <option key={s} value={s}>{humanize(s)}</option>)}
        </select></div>
      <div className="admin-panel-body no-pad">
        {loading ? <Loading /> : error ? <Err m={error} retry={() => void reload()} /> : !data?.items.length ? <Empty t="No requests" /> : (
          <div className="admin-table-wrap"><table className="admin-table">
            <thead><tr><th>Reference</th><th>Client</th><th>Area</th><th>Type</th><th>Capacity</th><th>Start · days</th><th>Quotes</th><th>Status</th><th /></tr></thead>
            <tbody>{data.items.map((r) => (
              <tr key={r.id}><td><strong>{r.referenceNumber}</strong></td><td>{r.clientName ?? r.clientEmail}</td><td>{r.area}</td><td>{r.vesselType}</td>
                <td>{tons(r.requiredCapacity, 'Any')}</td><td>{day(r.startDate)} · {r.durationDays}</td><td>{r.quotationCount}</td>
                <td><StatusBadge status={r.status} /></td>
                <td><button className="admin-btn-sm outline" onClick={() => void view(r.id)}>Details</button></td></tr>))}</tbody></table></div>)}
      </div>
      {data && <Pager page={data.page} pages={data.totalPages} set={setPage} />}

      {open && (
        <AdminModal title={`Request ${open.referenceNumber}`} onClose={() => { setOpen(null); }} footer={<>
          {['Submitted', 'Matched'].includes(open.status) && <button className="admin-btn-sm outline" onClick={() => void act(() => adminCharterApi.setRequestStatus(open.id, 'UnderReview'), 'Moved to review.')}>Mark under review</button>}
          {['UnderReview', 'Matched', 'Submitted'].includes(open.status) && <button className="admin-btn-sm outline" onClick={() => void act(() => adminCharterApi.rematch(open.id), 'Matching re-run.')}>Re-run matching</button>}
          {['UnderReview', 'Matched'].includes(open.status) && <button className="admin-btn-sm danger" onClick={() => void act(() => adminCharterApi.setRequestStatus(open.id, 'Rejected'), 'Request rejected.')}>Reject</button>}
          {!['Cancelled', 'Completed', 'Rejected', 'Draft'].includes(open.status) && <button className="admin-btn-sm danger" onClick={() => void act(() => adminCharterApi.setRequestStatus(open.id, 'Cancelled'), 'Request cancelled.')}>Cancel</button>}
        </>}>
          <p><StatusBadge status={open.status} /> · {open.clientName} ({open.clientEmail})</p>
          <p>{open.vesselType} in <strong>{open.area}</strong>, {tons(open.requiredCapacity, 'any tonnage')}, {day(open.startDate)} for {open.durationDays} days.</p>
          {open.additionalRequirements && <p style={{ whiteSpace: 'pre-wrap' }}>{open.additionalRequirements}</p>}
          <h4 style={{ margin: '14px 0 6px' }}>Matching results</h4>
          {!open.matches?.length ? <Empty t="No matches stored" /> : open.matches.map((m) => (
            <div key={m.id} className="ach-bar"><span>#{m.rank} {m.vessel?.name}</span><b>{m.score}%</b><span style={{ width: 'auto' }}>{money(m.costs.estimatedTotalCost, m.costs.currency)}</span></div>))}
        </AdminModal>
      )}
    </div>
  );
}

/* -------------------------------------------------------------- quotations */

function Quotations() {
  const [page, setPage] = useState(1);
  const [status, setStatus] = useState('');
  const { data, loading, error, reload } = useLoad(() => adminCharterApi.quotations(page, status || undefined), [page, status]);
  return (
    <div className="admin-panel">
      <div className="admin-panel-header"><h3>Quotations</h3>
        <select className="admin-input" style={{ maxWidth: 200 }} value={status} onChange={(e) => { setStatus(e.target.value); setPage(1); }} aria-label="Status filter">
          <option value="">All statuses</option>{['Requested', 'Submitted', 'Accepted', 'Rejected', 'Declined', 'Expired', 'Withdrawn'].map((s) => <option key={s}>{s}</option>)}
        </select></div>
      <div className="admin-panel-body no-pad">
        {loading ? <Loading /> : error ? <Err m={error} retry={() => void reload()} /> : !data?.items.length ? <Empty t="No quotations" /> : (
          <div className="admin-table-wrap"><table className="admin-table">
            <thead><tr><th>Request</th><th>Company</th><th>Vessel</th><th>Rate/day</th><th>Mob.</th><th>Demob.</th><th>Total</th><th>Client&apos;s offer</th><th>Valid until</th><th>Status</th></tr></thead>
            <tbody>{data.items.map((q) => (
              <tr key={q.id}><td><strong>{q.requestReference}</strong></td><td>{q.companyName}</td><td>{q.vessel?.name}</td>
                <td>{money(q.costs.dailyRate, q.costs.currency)}</td><td>{money(q.costs.mobilizationCost, q.costs.currency)}</td><td>{money(q.costs.demobilizationCost, q.costs.currency)}</td>
                <td><strong>{money(q.costs.estimatedTotalCost, q.costs.currency)}</strong></td><td>{q.counterOffer ? <span title={q.counterOffer.notes ?? undefined}>{money(q.counterOffer.costs.estimatedTotalCost, q.costs.currency)}{q.counterOffer.pending && ' (waiting for reply)'}</span> : '—'}</td><td>{q.status === 'Submitted' ? day(q.validUntil) : '—'}</td><td><StatusBadge status={q.status} /></td></tr>))}</tbody></table></div>)}
      </div>
      {data && <Pager page={data.page} pages={data.totalPages} set={setPage} />}
    </div>
  );
}

/* ---------------------------------------------------------------- bookings */

function Bookings() {
  const alert = useAlert();
  const [page, setPage] = useState(1);
  const [status, setStatus] = useState('');
  const { data, loading, error, reload } = useLoad(() => adminCharterApi.bookings(page, status || undefined), [page, status]);

  const act = async (b: CharterBooking, action: 'confirm' | 'start' | 'complete' | 'cancel') => {
    if (action === 'cancel' && !(await alert.confirm({ title: 'Cancel booking?', message: `Cancel ${b.referenceNumber}? The client is not charged.`, confirmText: 'Cancel booking', variant: 'danger' }))) return;
    try { await adminCharterApi.bookingAction(b.id, action, action === 'cancel' ? 'Cancelled by administrator' : undefined); alert.success('Booking updated.'); await reload(); } catch (e) { alert.error(formatApiError(e)); }
  };

  return (
    <div className="admin-panel">
      <div className="admin-panel-header"><h3>Bookings</h3>
        <select className="admin-input" style={{ maxWidth: 220 }} value={status} onChange={(e) => { setStatus(e.target.value); setPage(1); }} aria-label="Status filter">
          <option value="">All statuses</option>{['PendingConfirmation', 'Confirmed', 'InProgress', 'Completed', 'Cancelled'].map((s) => <option key={s} value={s}>{humanize(s)}</option>)}
        </select></div>
      <div className="admin-panel-body no-pad">
        {loading ? <Loading /> : error ? <Err m={error} retry={() => void reload()} /> : !data?.items.length ? <Empty t="No bookings" /> : (
          <div className="admin-table-wrap"><table className="admin-table">
            <thead><tr><th>Booking</th><th>Vessel</th><th>Company</th><th>Client</th><th>Dates</th><th>Total</th><th>Status</th><th /></tr></thead>
            <tbody>{data.items.map((b) => (
              <tr key={b.id}><td><strong>{b.referenceNumber}</strong></td><td>{b.vessel?.name}</td><td>{b.companyName}</td><td>{b.clientName}</td>
                <td>{day(b.startDate)} → {day(b.endDate)}</td><td>{money(b.estimatedTotalCost, b.currency)}</td><td><StatusBadge status={b.status} /></td>
                <td><div className="admin-actions-cell">
                  {b.status === 'PendingConfirmation' && <button className="admin-btn-sm success" onClick={() => void act(b, 'confirm')}>Confirm</button>}
                  {b.status === 'Confirmed' && <button className="admin-btn-sm primary" onClick={() => void act(b, 'start')}>Start</button>}
                  {b.status === 'InProgress' && <button className="admin-btn-sm primary" onClick={() => void act(b, 'complete')}>Complete</button>}
                  {(b.status === 'PendingConfirmation' || b.status === 'Confirmed') && <button className="admin-btn-sm danger" onClick={() => void act(b, 'cancel')}>Cancel</button>}
                </div></td></tr>))}</tbody></table></div>)}
      </div>
      {data && <Pager page={data.page} pages={data.totalPages} set={setPage} />}
    </div>
  );
}

/* ----------------------------------------------------------------- vessels */

function Vessels() {
  const alert = useAlert();
  const [page, setPage] = useState(1);
  const [approval, setApproval] = useState('');
  const { data, loading, error, reload } = useLoad(() => adminCharterApi.vessels(page, approval || undefined), [page, approval]);

  const act = async (fn: () => Promise<unknown>, ok: string) => {
    try { await fn(); alert.success(ok); await reload(); } catch (e) { alert.error(formatApiError(e)); }
  };

  return (
    <div className="admin-panel">
      <div className="admin-panel-header"><h3>Registered vessels</h3>
        <select className="admin-input" style={{ maxWidth: 200 }} value={approval} onChange={(e) => { setApproval(e.target.value); setPage(1); }} aria-label="Approval filter">
          <option value="">All</option><option>Pending</option><option>Approved</option><option>Rejected</option>
        </select></div>
      <div className="admin-panel-body no-pad">
        {loading ? <Loading /> : error ? <Err m={error} retry={() => void reload()} /> : !data?.items.length ? <Empty t="No charter vessels" /> : (
          <div className="admin-table-wrap"><table className="admin-table">
            <thead><tr><th>Vessel</th><th>Company</th><th>Type</th><th>Capacity</th><th>Area</th><th>Rate/day</th><th>Availability today</th><th>Approval</th><th /></tr></thead>
            <tbody>{data.items.map((v: CharterVessel) => (
              <tr key={v.id}><td><strong>{v.name}</strong><br /><small>{v.imoNumber ?? 'No IMO'}</small></td><td>{v.companyName}</td><td>{v.vesselType}</td>
                <td>{tons(v.capacity, '—')}</td><td>{v.operatingArea}</td><td>{money(v.dailyRate, v.currency)}</td>
                <td><StatusBadge status={v.availabilityStatus} /></td><td><StatusBadge status={v.approvalStatus} /></td>
                <td><div className="admin-actions-cell">
                  {v.approvalStatus !== 'Approved' && <button className="admin-btn-sm success" onClick={() => void act(() => adminCharterApi.approveVessel(v.id), 'Vessel approved.')}>Approve</button>}
                  {v.approvalStatus !== 'Rejected' && <button className="admin-btn-sm danger" onClick={() => void act(() => adminCharterApi.rejectVessel(v.id), 'Vessel rejected.')}>Reject</button>}
                  <select className="admin-input" style={{ width: 'auto', padding: '2px 6px' }} aria-label={`Status of ${v.name}`} value={v.status}
                    onChange={(e) => void act(() => adminCharterApi.setVesselStatus(v.id, e.target.value), 'Status updated.')}>
                    {['Available', 'Busy', 'UnderMaintenance', 'Inactive'].map((s) => <option key={s} value={s}>{humanize(s)}</option>)}
                  </select>
                </div></td></tr>))}</tbody></table></div>)}
      </div>
      {data && <Pager page={data.page} pages={data.totalPages} set={setPage} />}
    </div>
  );
}

/* --------------------------------------------------------------- companies */

function Companies() {
  const alert = useAlert();
  const [page, setPage] = useState(1);
  const [approval, setApproval] = useState('');
  const [rejecting, setRejecting] = useState<CharterCompany | null>(null);
  const [reason, setReason] = useState('');
  const { data, loading, error, reload } = useLoad(() => adminCharterApi.companies(page, approval || undefined), [page, approval]);

  const approve = async (c: CharterCompany) => {
    try { await adminCharterApi.approveCompany(c.id); alert.success(`${c.name} approved.`); await reload(); } catch (e) { alert.error(formatApiError(e)); }
  };
  const reject = async () => {
    if (!rejecting) return;
    try { await adminCharterApi.rejectCompany(rejecting.id, reason); alert.success('Company rejected.'); setRejecting(null); setReason(''); await reload(); } catch (e) { alert.error(formatApiError(e)); }
  };

  return (
    <div className="admin-panel">
      <div className="admin-panel-header"><h3>Companies</h3>
        <select className="admin-input" style={{ maxWidth: 200 }} value={approval} onChange={(e) => { setApproval(e.target.value); setPage(1); }} aria-label="Approval filter">
          <option value="">All</option><option>Pending</option><option>Approved</option><option>Rejected</option>
        </select></div>
      <div className="admin-panel-body no-pad">
        {loading ? <Loading /> : error ? <Err m={error} retry={() => void reload()} /> : !data?.items.length ? <Empty t="No companies" /> : (
          <div className="admin-table-wrap"><table className="admin-table">
            <thead><tr><th>Company</th><th>Contact</th><th>Country</th><th>Vessels</th><th>Registered</th><th>Approval</th><th /></tr></thead>
            <tbody>{data.items.map((c) => (
              <tr key={c.id}><td><strong>{c.name}</strong></td><td>{c.contactEmail}<br /><small>{c.phone}</small></td><td>{countryName(c.country)}</td><td>{c.vesselCount}</td>
                <td>{day(c.created)}</td><td><StatusBadge status={c.approvalStatus} />{c.rejectionReason && <><br /><small>{c.rejectionReason}</small></>}</td>
                <td><div className="admin-actions-cell">
                  {c.approvalStatus !== 'Approved' && <button className="admin-btn-sm success" onClick={() => void approve(c)}>Approve</button>}
                  {c.approvalStatus !== 'Rejected' && <button className="admin-btn-sm danger" onClick={() => { setRejecting(c); }}>Reject</button>}
                </div></td></tr>))}</tbody></table></div>)}
      </div>
      {data && <Pager page={data.page} pages={data.totalPages} set={setPage} />}

      {rejecting && (
        <AdminModal title={`Reject ${rejecting.name}`} onClose={() => { setRejecting(null); }} footer={<>
          <button className="admin-btn-sm outline" onClick={() => { setRejecting(null); }}>Cancel</button>
          <button className="admin-btn-sm danger" disabled={!reason.trim()} onClick={() => void reject()}>Reject company</button></>}>
          <div className="admin-field"><label htmlFor="rej">Reason (shown to the company)</label>
            <textarea id="rej" className="admin-input" rows={3} value={reason} onChange={(e) => { setReason(e.target.value); }} /></div>
        </AdminModal>
      )}
    </div>
  );
}

/* ----------------------------------------------------------------- matches */

function Matches() {
  const { data, loading, error, reload } = useLoad(() => adminCharterApi.matches(), []);
  return (
    <div className="admin-panel">
      <div className="admin-panel-header"><h3>Recent matching results</h3></div>
      <div className="admin-panel-body no-pad">
        {loading ? <Loading /> : error ? <Err m={error} retry={() => void reload()} /> : !data?.length ? <Empty t="No matching results yet" /> : (
          <div className="admin-table-wrap"><table className="admin-table">
            <thead><tr><th>Request</th><th>Rank</th><th>Vessel</th><th>Company</th><th>Score</th><th>Estimated total</th><th>Why</th></tr></thead>
            <tbody>{data.map((m) => (
              <tr key={m.id}><td><strong>{m.requestReference ?? "—"}</strong></td><td>{m.label} (#{m.rank})</td><td>{m.vessel?.name}</td><td>{m.vessel?.companyName}</td><td><strong>{m.score}%</strong></td>
                <td>{money(m.costs.estimatedTotalCost, m.costs.currency)}</td><td style={{ maxWidth: 420 }}><small>{m.explanation}</small></td></tr>))}</tbody></table></div>)}
      </div>
    </div>
  );
}

export default AdminCharter;
