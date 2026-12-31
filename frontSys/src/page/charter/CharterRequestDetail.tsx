import { useEffect, useState } from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router';
import { clientApi } from '../../api/charter';
import type { CharterQuotation } from '../../api/charter';
import CounterOfferModal from '../../component/Charter/CounterOfferModal';
import ChatPanel from '../../component/Charter/ChatPanel';
import { CostTable, Empty, ErrorBox, Loading, MatchCard, StatusBadge, day, dateTime, lastDay, money, useLoad, tonsPart } from '../../component/Charter/ui';
import { useAlert } from '../../context/AlertContext';
import { formatApiError } from '../../utils/formatApiError';

const FLOW = ['Draft', 'Submitted', 'UnderReview', 'Matched', 'QuotationRequested', 'QuotationSent', 'Accepted', 'Completed'];
const FLOW_LABEL: Record<string, string> = { UnderReview: 'Under review', QuotationRequested: 'Quotation requested', QuotationSent: 'Quotation sent' };

/** Request detail: lifecycle, ranked matching results and the quotation comparison. */
const CharterRequestDetail: React.FC = () => {
  const { id = '' } = useParams();
  const alert = useAlert();
  const navigate = useNavigate();
  const [busy, setBusy] = useState<string | null>(null);
  const [chatOpen, setChatOpen] = useState<string | null>(null);
  const [countering, setCountering] = useState<CharterQuotation | null>(null);

  const req = useLoad(() => clientApi.request(id), [id]);
  const quotes = useLoad(() => clientApi.quotations(id), [id]);
  const bookings = useLoad(() => clientApi.bookings(1), [id]);

  // Notifications link here with ?chat= or ?quotation=: refresh, open that chat and scroll to it.
  const [params, setParams] = useSearchParams();
  const chatId = params.get('chat');
  const focusId = chatId ?? params.get('quotation');
  useEffect(() => {
    if (!focusId) return;
    if (chatId) setChatOpen(chatId);
    void Promise.all([req.reload(), quotes.reload()]);
    // eslint-disable-next-line react-hooks/exhaustive-deps -- runs only when a link sets the params
  }, [chatId, focusId]);
  useEffect(() => {
    const card = focusId ? document.getElementById(`quotation-${focusId}`) : null;
    if (!card) return;
    card.scrollIntoView({ behavior: 'smooth', block: 'center' });
    setParams({}, { replace: true });
  }, [focusId, req.data, quotes.data, setParams]);

  const reloadAll = () => Promise.all([req.reload(), quotes.reload(), bookings.reload()]);

  const run = async (key: string, fn: () => Promise<unknown>, ok: string) => {
    setBusy(key);
    try { await fn(); alert.success(ok); await reloadAll(); } catch (e) { alert.error(formatApiError(e)); } finally { setBusy(null); }
  };

  if (req.loading && !req.data) return <section className="ch-section"><div className="ch-wrap"><Loading /></div></section>;
  if (!req.data) return <section className="ch-section"><div className="ch-wrap"><ErrorBox message={req.error ?? 'Request not found.'} /><Link to="/charter/my-requests" className="ch-btn ghost">Back to my requests</Link></div></section>;

  const r = req.data;
  const open = ['Matched', 'QuotationRequested', 'QuotationSent'].includes(r.status);
  const quotations = quotes.data ?? [];
  const booking = bookings.data?.items.find((b) => b.charterRequestId === r.id && b.status !== 'Cancelled');
  const submitted = quotations.filter((q) => q.status === 'Submitted');
  const cheapest = submitted.length > 1 ? Math.min(...submitted.map((q) => q.costs.estimatedTotalCost)) : null;
  const quoteFor = (vesselId?: string) => quotations.find((q) => q.vessel?.id === vesselId && ['Requested', 'Submitted', 'Accepted'].includes(q.status));
  const stage = FLOW.indexOf(r.status);

  const accept = async (q: CharterQuotation) => {
    const ok = await alert.confirm({
      title: 'Accept this quotation?',
      message: `${q.companyName} · ${q.vessel?.name}\nTotal ${money(q.costs.estimatedTotalCost, q.costs.currency)} for ${q.costs.durationDays} days from ${day(r.startDate)}. The vessel will be reserved for these dates.`,
      confirmText: 'Accept & book',
    });
    if (!ok) return;
    setBusy(q.id);
    try {
      const b = await clientApi.accept(q.id);
      alert.success(`Booking ${b.referenceNumber} created.`);
      void navigate(`/charter/bookings/${b.id}`);
    } catch (e) {
      alert.error(formatApiError(e));
      await reloadAll();
    } finally { setBusy(null); }
  };

  const reject = async (q: CharterQuotation) => {
    if (!(await alert.confirm({ title: 'Reject quotation?', message: `Reject the quotation from ${q.companyName}?`, confirmText: 'Reject', variant: 'danger' }))) return;
    void run(q.id, () => clientApi.reject(q.id), 'Quotation rejected.');
  };

  const cancel = async () => {
    if (!(await alert.confirm({ title: 'Cancel request?', message: 'Open quotations will be withdrawn.', confirmText: 'Cancel request', cancelText: 'Keep', variant: 'danger' }))) return;
    void run('cancel', () => clientApi.cancelRequest(r.id), 'Request cancelled.');
  };

  return (
    <section className="ch-section">
      <div className="ch-wrap">
        <p className="ch-muted"><Link to="/charter/my-requests">My requests</Link> / {r.referenceNumber}</p>
        <div className="ch-section-head" style={{ marginTop: 12 }}>
          <div>
            <p className="ch-eyebrow">Charter request</p>
            <h2>{r.referenceNumber} <StatusBadge status={r.status} /></h2>
            <p>{r.vesselType === 'Any' ? 'Any vessel' : r.vesselType} · {r.area}{tonsPart(r.requiredCapacity)} · {day(r.startDate)} – {lastDay(r.endDate)} ({r.durationDays} days)</p>
          </div>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
            {(r.status === 'UnderReview' || r.status === 'Matched') && (
              <button className="ch-btn ghost" disabled={busy !== null} onClick={() => void run('rematch', () => clientApi.rematch(r.id), 'Matching refreshed.')}><i className="ri-refresh-line" /> Re-run matching</button>
            )}
            {r.status !== 'Draft' && (
              <Link className="ch-btn ghost" to="/charter/request/new" title="Start a new request with the same details and pick another vessel type"
                state={{ criteria: { area: r.area, vesselType: r.vesselType, durationDays: r.durationDays, requiredCapacity: r.requiredCapacity, startDate: r.startDate.slice(0, 10) } }}>
                <i className="ri-swap-line" /> Try another vessel type
              </Link>
            )}
            {!['Cancelled', 'Completed', 'Rejected', 'Accepted'].includes(r.status) && (
              <button className="ch-btn danger" disabled={busy !== null} onClick={() => void cancel()}>Cancel request</button>
            )}
            {booking && <Link className="ch-btn primary" to={`/charter/bookings/${booking.id}`}>View booking</Link>}
          </div>
        </div>

        {['Rejected', 'Cancelled'].includes(r.status)
          ? <div className="ch-note">This request is {r.status.toLowerCase()}.</div>
          : <ol className="ch-timeline" aria-label="Request progress">
              {FLOW.map((s, i) => <li key={s} className={i < stage ? 'done' : i === stage ? 'now' : ''}>{FLOW_LABEL[s] ?? s}</li>)}
            </ol>}

        {r.additionalRequirements && <div className="ch-panel" style={{ marginTop: 18 }}><h3>Additional requirements</h3><p style={{ margin: 0, whiteSpace: 'pre-wrap' }}>{r.additionalRequirements}</p></div>}

        {r.status === 'Draft' && <div className="ch-note" style={{ marginTop: 18 }}>This request is still a draft. Submit it to start matching.
          <button className="ch-btn primary sm" style={{ marginLeft: 12 }} disabled={busy !== null} onClick={() => void run('submit', () => clientApi.submit(r.id), 'Request submitted.')}>Submit</button></div>}

        {/* ---------------------------------------------------------- matching results */}
        <h2 style={{ fontSize: '1.4rem', margin: '34px 0 14px' }}>Matching results</h2>
        {!r.matches || r.matches.length === 0 ? (
          <Empty icon="ri-radar-line" title={r.status === 'UnderReview' ? 'Under review by our team' : r.status === 'Draft' ? 'Not submitted yet' : 'No matching vessels'}>
            {r.status === 'UnderReview' ? 'No registered vessel fits yet. We will review your request and notify you when options appear.' : 'Matches appear here once the request is submitted.'}
          </Empty>
        ) : (
          <div className="ch-grid">
            {r.matches.map((m) => {
              const q = quoteFor(m.vessel?.id);
              return (
                <MatchCard key={m.id} match={m} actions={
                  q ? <span className="ch-badge blue" style={{ alignSelf: 'center' }}>Quotation {q.status.toLowerCase()}</span>
                    : open ? <button className="ch-btn primary" disabled={busy !== null}
                        onClick={() => void run(m.id, () => clientApi.requestQuotation(r.id, m.id), 'Quotation requested. The company has been notified.')}>
                        {busy === m.id ? 'Requesting…' : 'Request Quotation'}</button>
                      : null
                } />
              );
            })}
          </div>
        )}

        {/* ---------------------------------------------------------- quotations */}
        <h2 style={{ fontSize: '1.4rem', margin: '38px 0 14px' }}>Quotations</h2>
        {quotes.loading && <Loading />}
        {quotes.error && <ErrorBox message={quotes.error} onRetry={() => void quotes.reload()} />}
        {quotes.data && quotations.length === 0 && <Empty icon="ri-file-list-3-line" title="No quotations yet">Request a quotation from one of the matches above.</Empty>}
        <div className="ch-compare">
          {quotations.map((q) => {
            const live = q.status === 'Submitted';
            return (
              <article key={q.id} id={`quotation-${q.id}`} className={`ch-panel${cheapest !== null && live && q.costs.estimatedTotalCost === cheapest ? ' cheapest' : ''}`}>
                <div style={{ display: 'flex', justifyContent: 'space-between', gap: 8, alignItems: 'start' }}>
                  <div><p className="ch-eyebrow">{q.companyName}</p><h3 style={{ margin: 0 }}>{q.vessel?.name}</h3></div>
                  <StatusBadge status={q.status} />
                </div>
                {cheapest !== null && live && q.costs.estimatedTotalCost === cheapest && <p className="ch-badge green" style={{ margin: '8px 0 0' }}>Lowest total</p>}
                <div style={{ margin: '14px 0' }}>
                  {q.status === 'Requested' && q.counterOffer
                    ? <>
                        <div className="ch-note">You offered <strong>{money(q.counterOffer.costs.estimatedTotalCost, q.counterOffer.costs.currency)}</strong>. Waiting for the company to reply.</div>
                        <p className="ch-muted" style={{ margin: '12px 0 6px' }}>Company&apos;s last quotation:</p>
                        <CostTable costs={q.costs} />
                      </>
                    : q.status === 'Requested'
                    ? <p className="ch-muted">Waiting for the company to quote. Indicative total {money(q.costs.estimatedTotalCost, q.costs.currency)}.</p>
                    : <CostTable costs={q.costs} />}
                </div>
                {live && q.counterOffer && <p className="ch-muted">{q.counterOffer.costs.estimatedTotalCost === q.costs.estimatedTotalCost ? 'The company agreed to your offer.' : `You had offered ${money(q.counterOffer.costs.estimatedTotalCost, q.costs.currency)}.`}</p>}
                {q.validUntil && live && <p className="ch-muted">Valid until {dateTime(q.validUntil)}</p>}
                {q.notes && <p className="ch-muted" style={{ whiteSpace: 'pre-wrap', marginTop: 6 }}>{q.notes}</p>}
                {q.status !== 'Withdrawn' && (
                  <div style={{ marginTop: 12 }}>
                    <button type="button" className="ch-btn ghost sm" onClick={() => { setChatOpen(chatOpen === q.id ? null : q.id); }}>
                      <i className="ri-chat-3-line" /> {chatOpen === q.id ? 'Hide chat' : `Chat with ${q.companyName}`}
                    </button>
                    {chatOpen === q.id && <div style={{ marginTop: 10 }}><ChatPanel load={() => clientApi.messages(q.id)} send={(b) => clientApi.sendMessage(q.id, b)} /></div>}
                  </div>
                )}
                {live && open && (
                  <div className="ch-card-actions" style={{ marginTop: 14 }}>
                    <button className="ch-btn primary" disabled={busy !== null} onClick={() => void accept(q)}>{busy === q.id ? 'Working…' : 'Accept'}</button>
                    <button className="ch-btn ghost" disabled={busy !== null} onClick={() => { setCountering(q); }}>Counter-offer</button>
                    <button className="ch-btn danger" disabled={busy !== null} onClick={() => void reject(q)}>Reject</button>
                  </div>
                )}
              </article>
            );
          })}
        </div>
      </div>
      {countering && <CounterOfferModal q={countering} onClose={() => { setCountering(null); }} onDone={() => { setCountering(null); void reloadAll(); }} />}
    </section>
  );
};

export default CharterRequestDetail;
