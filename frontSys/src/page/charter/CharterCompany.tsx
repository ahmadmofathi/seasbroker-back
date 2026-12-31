import { useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import { companyApi } from '../../api/charter';
import type { CharterQuotation, CharterVessel } from '../../api/charter';
import ChatPanel from '../../component/Charter/ChatPanel';
import VesselFormModal from '../../component/Charter/VesselFormModal';
import { BookedPeriods, Empty, ErrorBox, Loading, Modal, StatusBadge, VesselImage, day, money, useLoad, tons, tonsPart } from '../../component/Charter/ui';
import { useCharterConfig } from '../../component/Charter/SearchPanel';
import { useAlert } from '../../context/AlertContext';
import { formatApiError } from '../../utils/formatApiError';
import { countryName, countryByIso, toE164, validatePhone } from '../../data/countries';
import { CountrySelect, PhoneField } from '../../component/Charter/CountryPhone';

const TABS = ['fleet', 'requests', 'quotations', 'bookings', 'profile'] as const;
type Tab = typeof TABS[number];

/** Company charter management: fleet, incoming requests, quotations, bookings and profile. */
const CharterCompany: React.FC = () => {
  const alert = useAlert();
  const [tab, setTab] = useState<Tab>('fleet');
  const [editing, setEditing] = useState<CharterVessel | null | 'new'>(null);
  const [quoting, setQuoting] = useState<CharterQuotation | null>(null);
  const [chatting, setChatting] = useState<CharterQuotation | null>(null);

  const profile = useLoad(() => companyApi.profile(), []);
  const vessels = useLoad(() => companyApi.vessels(), []);
  const requests = useLoad(() => companyApi.requests(), []);
  const quotations = useLoad(() => companyApi.quotations(), []);
  const bookings = useLoad(() => companyApi.bookings(), []);

  // Notifications link here with ?tab=, plus ?chat= or ?quote= for one quotation. The params are
  // used once and removed, so clicking the same notification again still works.
  const [params, setParams] = useSearchParams();
  useEffect(() => {
    const to = TABS.find((t) => t === params.get('tab'));
    const chatId = params.get('chat');
    const id = chatId ?? params.get('quote');
    if (!to && !id) return;
    if (to) setTab(to);
    if (to === 'requests') void requests.reload();
    if (to === 'bookings') void Promise.all([bookings.reload(), quotations.reload()]);
    if (id) {
      // Fetched fresh: the quotation may be newer than the list on screen.
      companyApi.quotations().then((list) => {
        quotations.setData(list);
        const q = list.items.find((x) => x.id === id);
        if (!q) alert.info('This quotation is no longer available.');
        else if (chatId) setChatting(q);
        else if (q.status === 'Requested') setQuoting(q);
      }).catch((e: unknown) => { alert.error(formatApiError(e)); });
    }
    setParams({}, { replace: true });
    // eslint-disable-next-line react-hooks/exhaustive-deps -- runs only when a link sets the params
  }, [params]);

  const toAnswer = quotations.data?.items.filter((q) => q.status === 'Requested').length ?? 0;
  const live = bookings.data?.items.filter((b) => ['PendingConfirmation', 'Confirmed', 'InProgress'].includes(b.status)).length ?? 0;
  const approved = profile.data?.approvalStatus === 'Approved';

  const deactivate = async (v: CharterVessel) => {
    if (!(await alert.confirm({ title: 'Deactivate vessel?', message: `${v.name} will no longer be offered for charter.`, confirmText: 'Deactivate', variant: 'danger' }))) return;
    try { await companyApi.deactivateVessel(v.id); alert.success('Vessel deactivated.'); await vessels.reload(); } catch (e) { alert.error(formatApiError(e)); }
  };

  const decline = async (q: CharterQuotation) => {
    if (!(await alert.confirm({ title: 'Decline this request?', message: `Decline to quote ${q.requestReference}?`, confirmText: 'Decline', variant: 'danger' }))) return;
    try { await companyApi.declineQuotation(q.id); alert.success('Declined.'); await Promise.all([quotations.reload(), requests.reload()]); } catch (e) { alert.error(formatApiError(e)); }
  };

  return (
    <section className="ch-section">
      <div className="ch-wrap">
        <div className="ch-section-head">
          <div><p className="ch-eyebrow">Company area</p><h2>{profile.data?.name ?? 'Charter management'}</h2><p>Manage your fleet, quote client requests and run your bookings.</p></div>
          {tab === 'fleet' && <button className="ch-btn primary" onClick={() => { setEditing('new'); }}><i className="ri-add-line" /> Register vessel</button>}
        </div>

        {profile.data && !approved && (
          <div className="ch-note" style={{ marginBottom: 18 }}>
            {profile.data.approvalStatus === 'Pending'
              ? <><strong>Your company is awaiting approval.</strong> You can register vessels now, but nothing is listed or matched until an administrator approves your company.</>
              : <><strong>Your company was rejected.</strong> {profile.data.rejectionReason}</>}
          </div>
        )}

        <div className="ch-stats">
          <div className="ch-stat"><strong>{vessels.data?.totalItems ?? '—'}</strong><span>Vessels</span></div>
          <div className="ch-stat"><strong>{vessels.data?.items.filter((v) => v.approvalStatus === 'Pending').length ?? '—'}</strong><span>Awaiting approval</span></div>
          <div className={`ch-stat${toAnswer ? ' alert' : ''}`}><strong>{toAnswer}</strong><span>Quotations to answer</span></div>
          <div className="ch-stat"><strong>{live}</strong><span>Active bookings</span></div>
        </div>

        <div className="ch-tabs" role="tablist">
          {TABS.map((t) => (
            <button key={t} role="tab" aria-selected={tab === t} className={tab === t ? 'active' : ''} onClick={() => { setTab(t); }}>
              {t[0].toUpperCase() + t.slice(1)}{t === 'quotations' && toAnswer > 0 ? ` (${toAnswer})` : ''}
            </button>
          ))}
        </div>

        {/* ------------------------------------------------------------ fleet */}
        {tab === 'fleet' && (<>
          {vessels.loading && <Loading />}
          {vessels.error && <ErrorBox message={vessels.error} onRetry={() => void vessels.reload()} />}
          {vessels.data && (vessels.data.items.length === 0
            ? <Empty icon="ri-ship-2-line" title="No vessels yet">Register your first vessel to start receiving requests.</Empty>
            : <div className="ch-grid">{vessels.data.items.map((v) => (
                <article className="ch-card vessel" key={v.id}>
                  <div className="ch-card-media"><VesselImage vessel={v} /><span className="ch-card-status"><StatusBadge status={v.status} /></span></div>
                  <div className="ch-card-body">
                    <div style={{ display: 'flex', justifyContent: 'space-between', gap: 8 }}><h3>{v.name}</h3><StatusBadge status={v.approvalStatus} /></div>
                    <p className="ch-muted">{v.vesselType}{tonsPart(v.capacity)} · {v.operatingArea}</p>
                    {v.approvalStatus !== 'Approved' && v.companyApprovalStatus !== 'Approved' && (
                      <p className="ch-note" style={{ margin: '6px 0' }}>Not published: your company has to be approved first, then the vessel.</p>
                    )}
                    <BookedPeriods periods={v.bookedPeriods} />
                    <p className="ch-muted">{money(v.dailyRate, v.currency)}/day · mob {money(v.mobilizationCost, v.currency)} · demob {money(v.demobilizationCost, v.currency)}</p>
                    <div className="ch-card-actions">
                      <button className="ch-btn ghost sm" onClick={() => { setEditing(v); }}>Edit</button>
                      <Link className="ch-btn ghost sm" to={`/charter/company/vessels/${v.id}`}>View page</Link>
                      {v.status !== 'Inactive' && <button className="ch-btn danger sm" onClick={() => void deactivate(v)}>Deactivate</button>}
                    </div>
                  </div>
                </article>))}</div>)}
        </>)}

        {/* --------------------------------------------------------- requests */}
        {tab === 'requests' && (<>
          {requests.loading && <Loading />}
          {requests.error && <ErrorBox message={requests.error} onRetry={() => void requests.reload()} />}
          {requests.data && (requests.data.items.length === 0
            ? <Empty icon="ri-inbox-line" title="No relevant requests yet">Requests appear here when one of your vessels is matched.</Empty>
            : <div className="ch-table-wrap"><table className="ch-table">
                <thead><tr><th>Reference</th><th>Area</th><th>Capacity</th><th>Period</th><th>Requirements</th><th>Your match</th><th>Status</th></tr></thead>
                <tbody>{requests.data.items.map((r) => (
                  <tr key={r.id}>
                    <td><strong>{r.referenceNumber}</strong></td><td>{r.area}</td><td>{tons(r.requiredCapacity, 'Any')}</td>
                    <td>{day(r.startDate)} · {r.durationDays}d</td>
                    <td style={{ maxWidth: 260 }}>{r.additionalRequirements ?? <span className="ch-muted">—</span>}</td>
                    <td><button className="ch-link" onClick={() => void showMatch(r.id)}>View</button></td>
                    <td><StatusBadge status={r.status} /></td>
                  </tr>))}</tbody></table></div>)}
        </>)}

        {/* ------------------------------------------------------- quotations */}
        {tab === 'quotations' && (<>
          {quotations.loading && <Loading />}
          {quotations.error && <ErrorBox message={quotations.error} onRetry={() => void quotations.reload()} />}
          {quotations.data && (quotations.data.items.length === 0
            ? <Empty icon="ri-file-list-3-line" title="No quotation requests yet" />
            : <div className="ch-table-wrap"><table className="ch-table">
                <thead><tr><th>Request</th><th>Client</th><th>Vessel</th><th>Period</th><th>Total</th><th>Valid until</th><th>Status</th><th /></tr></thead>
                <tbody>{quotations.data.items.map((q) => (
                  <tr key={q.id}>
                    <td><strong>{q.requestReference}</strong><br /><small className="ch-muted">{q.area}</small></td>
                    <td>{q.clientName ?? '—'}{q.client?.companyName && <><br /><small className="ch-muted">{q.client.companyName}</small></>}</td><td>{q.vessel?.name}</td>
                    <td>{day(q.startDate)} · {q.costs.durationDays}d</td>
                    <td>{money(q.costs.estimatedTotalCost, q.costs.currency)}{q.counterOffer && <><br /><small className="ch-muted">Client offered {money(q.counterOffer.costs.estimatedTotalCost, q.costs.currency)}</small></>}</td>
                    <td>{q.status === 'Submitted' ? day(q.validUntil) : '—'}</td>
                    <td><StatusBadge status={q.status} /></td>
                    <td><div className="actions">
                      {q.status === 'Requested' && <><button className="ch-btn primary sm" onClick={() => { setQuoting(q); }}>{q.counterOffer ? 'Review offer' : 'Quote'}</button><button className="ch-btn danger sm" onClick={() => void decline(q)}>Decline</button></>}
                      {q.status !== 'Withdrawn' && <button className="ch-btn ghost sm" onClick={() => { setChatting(q); }}><i className="ri-chat-3-line" /> Chat</button>}
                      {q.status === 'Accepted' && <span className="ch-muted">See bookings</span>}
                    </div></td>
                  </tr>))}</tbody></table></div>)}
        </>)}

        {/* ---------------------------------------------------------- bookings */}
        {tab === 'bookings' && (<>
          {bookings.loading && <Loading />}
          {bookings.error && <ErrorBox message={bookings.error} onRetry={() => void bookings.reload()} />}
          {bookings.data && (bookings.data.items.length === 0
            ? <Empty icon="ri-ship-line" title="No bookings yet" />
            : <div className="ch-table-wrap"><table className="ch-table">
                <thead><tr><th>Booking</th><th>Vessel</th><th>Client</th><th>Dates</th><th>Total</th><th>Status</th><th /></tr></thead>
                <tbody>{bookings.data.items.map((b) => (
                  <tr key={b.id}>
                    <td><strong>{b.referenceNumber}</strong></td><td>{b.vessel?.name}</td><td>{b.clientName}</td>
                    <td>{day(b.startDate)} → {day(b.endDate)}</td><td>{money(b.estimatedTotalCost, b.currency)}</td>
                    <td><StatusBadge status={b.status} /></td>
                    <td><Link className="ch-btn ghost sm" to={`/charter/company/bookings/${b.id}`}>{b.status === 'PendingConfirmation' ? 'Review & confirm' : 'Open'}</Link></td>
                  </tr>))}</tbody></table></div>)}
        </>)}

        {tab === 'profile' && profile.data && <ProfileForm onSaved={() => void profile.reload()} initial={profile.data} />}
      </div>

      {editing && <VesselFormModal vessel={editing === 'new' ? null : editing} onClose={() => { setEditing(null); }} onSaved={() => void vessels.reload()} />}
      {chatting && (
        <Modal title={`Chat · ${chatting.requestReference}`} onClose={() => { setChatting(null); }}>
          <ChatPanel load={() => companyApi.messages(chatting.id)} send={(b) => companyApi.sendMessage(chatting.id, b)} />
        </Modal>
      )}
      {quoting && <QuoteModal q={quoting} onClose={() => { setQuoting(null); }} onDone={() => { setQuoting(null); void Promise.all([quotations.reload(), requests.reload()]); }} />}
    </section>
  );

  async function showMatch(requestId: string) {
    try {
      const r = await companyApi.request(requestId);
      const m = r.matches?.[0];
      alert.info(m ? `${m.vessel?.name}: score ${m.score}%. ${m.explanation}` : 'No recommendation stored for your vessels.', `Request ${r.referenceNumber}`);
    } catch (e) { alert.error(formatApiError(e)); }
  }
};

const QuoteModal: React.FC<{ q: CharterQuotation; onClose: () => void; onDone: () => void }> = ({ q, onClose, onDone }) => {
  const alert = useAlert();
  const { config } = useCharterConfig();
  // A counter-offer fills the form, so sending it unchanged means agreeing to the client's price.
  const offer = q.counterOffer;
  const start = offer?.costs ?? q.costs;
  const [f, setF] = useState({ daily: String(start.dailyRate), mob: String(start.mobilizationCost), demob: String(start.demobilizationCost), days: '7', notes: '' });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const set = (k: keyof typeof f, v: string) => { setF((p) => ({ ...p, [k]: v })); };

  const rental = Number(f.daily || 0) * q.costs.durationDays;
  const total = rental + Number(f.mob || 0) + Number(f.demob || 0);
  const cur = q.costs.currency || config?.currency || '';
  const agree = !!offer && Math.abs(total - offer.costs.estimatedTotalCost) < 0.005;

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true); setError(null);
    try {
      await companyApi.submitQuotation(q.id, { dailyRate: Number(f.daily), mobilizationCost: Number(f.mob || 0), demobilizationCost: Number(f.demob || 0), validityDays: Number(f.days), notes: f.notes.trim() || undefined });
      alert.success(agree ? 'You agreed to the offer. The client can now accept and book.' : 'Quotation sent to the client.');
      onDone();
    } catch (err) { setError(formatApiError(err)); } finally { setBusy(false); }
  };

  return (
    <Modal title={`Quote ${q.requestReference}`} onClose={onClose} footer={<>
      <button className="ch-btn ghost" onClick={onClose}>Cancel</button>
      <button type="submit" form="quote-form" className="ch-btn primary" disabled={busy}>{busy ? 'Sending…' : agree ? 'Agree to this price' : 'Send quotation'}</button></>}>
      {offer && (
        <div className="ch-note" style={{ marginBottom: 16 }}>
          <strong>Counter-offer: {money(offer.costs.estimatedTotalCost, cur)}</strong> (your quotation was {money(q.costs.estimatedTotalCost, cur)}).
          {offer.notes && <p style={{ margin: '6px 0 0', whiteSpace: 'pre-wrap' }}>{offer.notes}</p>}
          <p style={{ margin: '6px 0 0' }}>The form below has the client&apos;s prices. Send them as they are to agree, or change them to quote again.</p>
        </div>
      )}
      <div className="ch-panel" style={{ boxShadow: 'none', marginBottom: 16 }}>
        <h3>Client requirements</h3>
        <dl className="ch-facts">
          <div><dt>Client</dt><dd>{q.clientName ?? '—'}</dd></div><div><dt>Vessel</dt><dd>{q.vessel?.name}</dd></div>
          {q.client?.companyName && <div><dt>Client company</dt><dd>{q.client.companyName}</dd></div>}
          {q.client?.jobRole && <div><dt>Role</dt><dd>{q.client.jobRole}</dd></div>}
          {q.client?.projectField && <div><dt>Project / field</dt><dd>{q.client.projectField}</dd></div>}
          {q.client?.country && <div><dt>Country</dt><dd>{countryName(q.client.country)}</dd></div>}
          {q.client?.phone && <div><dt>Phone</dt><dd>{q.client.phone}</dd></div>}
          {q.client?.email && <div><dt>Email</dt><dd>{q.client.email}</dd></div>}
          <div><dt>Area</dt><dd>{q.area}</dd></div><div><dt>Required capacity</dt><dd>{tons(q.requiredCapacity, 'Any')}</dd></div>
          <div><dt>Start</dt><dd>{day(q.startDate)}</dd></div><div><dt>Duration</dt><dd>{q.costs.durationDays} days</dd></div>
          {q.matchScore != null && <div><dt>Matching score</dt><dd>{q.matchScore}%</dd></div>}
        </dl>
        {q.additionalRequirements && <p style={{ margin: '12px 0 0', whiteSpace: 'pre-wrap' }}>{q.additionalRequirements}</p>}
      </div>
      <form id="quote-form" className="ch-form-grid" onSubmit={(e) => void submit(e)}>
        <label className="ch-field"><span>Daily rate ({cur}) *</span><input className="ch-input" type="number" required min={0.01} step="0.01" value={f.daily} onChange={(e) => { set('daily', e.target.value); }} /></label>
        <label className="ch-field"><span>Valid for (days) *</span><input className="ch-input" type="number" required min={1} max={90} value={f.days} onChange={(e) => { set('days', e.target.value); }} /></label>
        <label className="ch-field"><span>Mobilization ({cur})</span><input className="ch-input" type="number" min={0} step="0.01" value={f.mob} onChange={(e) => { set('mob', e.target.value); }} /></label>
        <label className="ch-field"><span>Demobilization ({cur})</span><input className="ch-input" type="number" min={0} step="0.01" value={f.demob} onChange={(e) => { set('demob', e.target.value); }} /></label>
        <label className="ch-field full"><span>Notes to the client</span><textarea className="ch-input" maxLength={2000} value={f.notes} onChange={(e) => { set('notes', e.target.value); }} /></label>
        <dl className="ch-costs full" style={{ gridColumn: '1 / -1' }}>
          <div><dt>Rental ({q.costs.durationDays} days)</dt><dd>{money(rental, cur)}</dd></div>
          <div className="total"><dt>Estimated total</dt><dd>{money(total, cur)}</dd></div>
        </dl>
        {error && <div className="ch-alert full" role="alert"><i className="ri-error-warning-line" /> {error}</div>}
      </form>
    </Modal>
  );
};

/** Shows a stored +E.164 phone without its country code, so the field matches the country picker. */
const stripDial = (phone?: string | null, iso?: string | null): string => {
  const c = countryByIso(iso);
  const p = phone ?? '';
  return c && p.startsWith(`+${c.dial}`) ? p.slice(c.dial.length + 1) : p.replace(/^\+/, '');
};

const ProfileForm: React.FC<{ initial: { name: string; phone?: string | null; country?: string | null; description?: string | null; contactEmail: string; approvalStatus: string }; onSaved: () => void }> = ({ initial, onSaved }) => {
  const alert = useAlert();
  const [f, setF] = useState({ name: initial.name, phone: stripDial(initial.phone, initial.country), country: countryByIso(initial.country) ? initial.country! : '', description: initial.description ?? '' });
  const [busy, setBusy] = useState(false);
  const set = (k: keyof typeof f, v: string) => { setF((p) => ({ ...p, [k]: v })); };
  const save = async (e: React.FormEvent) => {
    e.preventDefault();
    const country = countryByIso(f.country);
    const problem = !country ? 'Pick a country from the list.' : validatePhone(country, f.phone);
    if (problem || !country) { alert.error(problem ?? 'Pick a country from the list.'); return; }
    setBusy(true);
    try { await companyApi.updateProfile({ ...f, phone: toE164(country, f.phone) }); alert.success('Profile saved.'); onSaved(); } catch (err) { alert.error(formatApiError(err)); } finally { setBusy(false); }
  };
  return (
    <form className="ch-form-card" style={{ maxWidth: 680 }} onSubmit={(e) => void save(e)}>
      <div className="ch-form-grid">
        <label className="ch-field full"><span>Company name</span><input className="ch-input" required value={f.name} onChange={(e) => { set('name', e.target.value); }} /></label>
        <label className="ch-field"><span>Contact email</span><input className="ch-input" disabled value={initial.contactEmail} /></label>
        <label className="ch-field"><span>Approval</span><div><StatusBadge status={initial.approvalStatus} /></div></label>
        <CountrySelect required value={f.country} onChange={(iso) => { set('country', iso); }} />
        <PhoneField country={f.country} value={f.phone} onChange={(v) => { set('phone', v); }} />
        <label className="ch-field full"><span>About the company</span><textarea className="ch-input" maxLength={2000} value={f.description} onChange={(e) => { set('description', e.target.value); }} /></label>
      </div>
      <button className="ch-btn primary" style={{ marginTop: 18 }} disabled={busy}>{busy ? 'Saving…' : 'Save profile'}</button>
    </form>
  );
};

export default CharterCompany;
