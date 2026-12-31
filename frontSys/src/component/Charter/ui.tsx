import { useCallback, useEffect, useState, type ReactNode } from 'react';
import { Link } from 'react-router';
import { imageUrl } from '../../api/charter';
import type { CharterMatch, CharterVessel, CostBreakdown } from '../../api/charter';
import { formatApiError } from '../../utils/formatApiError';

/* ------------------------------------------------------------ formatting */

export const money = (n: number | null | undefined, currency: string): string =>
  n == null ? '—' : `${new Intl.NumberFormat('en-US', { minimumFractionDigits: 0, maximumFractionDigits: 2 }).format(n)} ${currency}`;

/** Tonnage is optional; 0 means it was not given. */
export const tons = (n: number | null | undefined, none = 'Not specified'): string => (n ? `${n.toLocaleString()} t` : none);
/** " · 800 t" for one-line summaries, or nothing. */
export const tonsPart = (n: number | null | undefined): string => (n ? ` · ${n.toLocaleString()} t` : '');

/** API dates are whole UTC days without a zone, e.g. 2027-01-15T00:00:00. */
export const day = (iso?: string | null): string => {
  if (!iso) return '—';
  const d = new Date(`${iso.slice(0, 10)}T00:00:00Z`);
  return d.toLocaleDateString('en-GB', { day: '2-digit', month: 'short', year: 'numeric', timeZone: 'UTC' });
};

export const dateTime = (iso?: string | null): string =>
  iso ? new Date(iso.endsWith('Z') ? iso : `${iso}Z`).toLocaleString('en-GB', { dateStyle: 'medium', timeStyle: 'short' }) : '—';

/** Last-day-inclusive end for display (API end dates are exclusive). */
export const lastDay = (endExclusive: string): string => {
  const d = new Date(`${endExclusive.slice(0, 10)}T00:00:00Z`);
  d.setUTCDate(d.getUTCDate() - 1);
  return day(d.toISOString());
};

export const humanize = (s: string): string => s.replace(/([a-z])([A-Z])/g, '$1 $2');

export const todayIso = (): string => new Date().toISOString().slice(0, 10);

/* ------------------------------------------------------------- data hook */

export function useLoad<T>(fn: () => Promise<T>, deps: unknown[] = []) {
  const [data, setData] = useState<T | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  // eslint-disable-next-line react-hooks/exhaustive-deps
  const run = useCallback(fn, deps);

  const reload = useCallback(async () => {
    setLoading(true);
    try {
      setData(await run());
      setError(null);
    } catch (e) {
      setError(formatApiError(e));
    } finally {
      setLoading(false);
    }
  }, [run]);

  useEffect(() => { void reload(); }, [reload]);
  return { data, error, loading, reload, setData };
}

/* ------------------------------------------------------------ small bits */

const STATUS_TONE: Record<string, string> = {
  Available: 'green', Approved: 'green', Confirmed: 'green', Completed: 'green', Accepted: 'green', Matched: 'blue',
  Busy: 'gray', Inactive: 'gray', Withdrawn: 'gray', Draft: 'gray', Expired: 'gray', Cancelled: 'gray',
  UnderMaintenance: 'red', Rejected: 'red', Declined: 'red',
  Pending: 'amber', PendingConfirmation: 'amber', Requested: 'amber', Submitted: 'blue', UnderReview: 'amber',
  QuotationRequested: 'amber', QuotationSent: 'blue', InProgress: 'blue',
};

export function StatusBadge({ status }: { status: string }) {
  return <span className={`ch-badge ${STATUS_TONE[status] ?? 'gray'}`}>{humanize(status)}</span>;
}

export function Loading({ label = 'Loading…' }: { label?: string }) {
  return <div className="ch-state" role="status"><span className="ch-spinner" />{label}</div>;
}

export function ErrorBox({ message, onRetry }: { message: string; onRetry?: () => void }) {
  return (
    <div className="ch-alert" role="alert">
      <i className="ri-error-warning-line" /> <span>{message}</span>
      {onRetry && <button type="button" className="ch-link" onClick={onRetry}>Retry</button>}
    </div>
  );
}

export function Empty({ icon = 'ri-ship-line', title, children }: { icon?: string; title: string; children?: ReactNode }) {
  return (
    <div className="ch-state empty">
      <i className={icon} />
      <strong>{title}</strong>
      {children && <p>{children}</p>}
    </div>
  );
}

export function Pager({ page, totalPages, onPage }: { page: number; totalPages: number; onPage: (p: number) => void }) {
  if (totalPages <= 1) return null;
  return (
    <div className="ch-pager">
      <button type="button" className="ch-btn ghost sm" disabled={page <= 1} onClick={() => { onPage(page - 1); }}>‹ Previous</button>
      <span>Page {page} of {totalPages}</span>
      <button type="button" className="ch-btn ghost sm" disabled={page >= totalPages} onClick={() => { onPage(page + 1); }}>Next ›</button>
    </div>
  );
}

export function Modal({ title, onClose, children, footer }: { title: string; onClose: () => void; children: ReactNode; footer?: ReactNode }) {
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && onClose();
    window.addEventListener('keydown', onKey);
    return () => { window.removeEventListener('keydown', onKey); };
  }, [onClose]);

  // Clicking outside doesn't close: selecting text and releasing the mouse out there counts as
  // an outside click, and it threw away everything typed in the form.
  return (
    <div className="ch-modal-overlay" role="presentation">
      <div className="ch-modal" role="dialog" aria-modal="true" aria-label={title}>
        <div className="ch-modal-head">
          <h3>{title}</h3>
          <button type="button" className="ch-icon-btn" onClick={onClose} aria-label="Close"><i className="ri-close-line" /></button>
        </div>
        <div className="ch-modal-body">{children}</div>
        {footer && <div className="ch-modal-foot">{footer}</div>}
      </div>
    </div>
  );
}

/* --------------------------------------------------------------- vessels */

export function VesselImage({ vessel, className = '' }: { vessel: Pick<CharterVessel, 'imageUrls' | 'vesselType' | 'name'>; className?: string }) {
  const first = vessel.imageUrls[0];
  return first
    ? <img className={`ch-vessel-img ${className}`} src={imageUrl(first)} alt={vessel.name} loading="lazy" />
    : <div className={`ch-vessel-img placeholder ${className}`} aria-label={`${vessel.name} (no photo)`}>
        <i className={/Tug|AHT/.test(vessel.vesselType) ? 'ri-anchor-line' : 'ri-ship-2-line'} />
      </div>;
}

export function CostTable({ costs }: { costs: CostBreakdown }) {
  const c = costs.currency;
  return (
    <dl className="ch-costs">
      <div><dt>Daily rental rate</dt><dd>{money(costs.dailyRate, c)}</dd></div>
      <div><dt>Requested duration</dt><dd>{costs.durationDays} days</dd></div>
      <div><dt>Total rental cost</dt><dd>{money(costs.totalRentalCost, c)}</dd></div>
      <div><dt>Mobilization</dt><dd>{money(costs.mobilizationCost, c)}</dd></div>
      <div><dt>Demobilization</dt><dd>{money(costs.demobilizationCost, c)}</dd></div>
      <div className="total"><dt>Estimated total</dt><dd>{money(costs.estimatedTotalCost, c)}</dd></div>
    </dl>
  );
}

export const BREAKDOWN_LABELS: Record<string, string> = {
  CharterArea: 'Area', CharterCapacity: 'Capacity fit', CharterPrice: 'Price', CharterReliability: 'Reliability',
};

export function ScoreRing({ score }: { score: number }) {
  return (
    <div className="ch-score" aria-label={`Matching score ${score} out of 100`}>
      <strong>{Math.round(score)}</strong><span>% match</span>
    </div>
  );
}

/** Ranked recommendation card used on the dashboard, the request page and the comparison. */
export function MatchCard({ match, actions }: { match: CharterMatch; actions?: ReactNode }) {
  const v = match.vessel;
  if (!v) return null;
  return (
    <article className={`ch-card match${match.rank === 1 ? ' best' : ''}`}>
      <div className="ch-card-media">
        <VesselImage vessel={v} />
        <span className={`ch-rank${match.rank === 1 ? ' best' : ''}`}>{match.rank === 1 ? 'Option 1 · Best Match' : `Option ${match.rank} · Alternative`}</span>
        <span className="ch-card-status"><StatusBadge status={v.availabilityStatus} /></span>
      </div>
      <div className="ch-card-body">
        <div className="ch-card-top">
          <div>
            <p className="ch-eyebrow">{v.companyName}</p>
            <h3>{v.name}</h3>
            <p className="ch-muted">{v.vesselType}{tonsPart(v.capacity)} · {v.operatingArea}</p>
          </div>
          <ScoreRing score={match.score} />
        </div>
        <p className="ch-why"><i className="ri-lightbulb-flash-line" /> {match.explanation}</p>
        <div className="ch-bars">
          {Object.entries(match.breakdown).map(([k, val]) => (
            <div key={k} title={`${BREAKDOWN_LABELS[k] ?? k}: ${val} points`}>
              <span>{BREAKDOWN_LABELS[k] ?? k} <b>{val.toFixed(1)}</b></span>
              <i style={{ width: `${Math.max(4, (val / Math.max(...Object.values(match.breakdown), 1)) * 100)}%` }} />
            </div>
          ))}
        </div>
        <CostTable costs={match.costs} />
        <div className="ch-card-actions">
          <Link className="ch-btn ghost" to={`/charter/vessels/${v.id}`}>View details</Link>
          {actions}
        </div>
      </div>
    </article>
  );
}

const STATUS_DOT: Record<string, string> = { Available: 'green', Busy: 'gray', UnderMaintenance: 'red', Inactive: 'gray' };

/** Compact list row for a ranked match: photo + name + capacity + the two prices that matter, actions on the right. */
export function MatchRow({ match, actions }: { match: CharterMatch; actions?: ReactNode }) {
  const v = match.vessel;
  if (!v) return null;
  const { costs } = match;
  return (
    <article className={`ch-row${match.rank === 1 ? ' best' : ''}`}>
      <div className="ch-row-media">
        <span className={`ch-rank${match.rank === 1 ? ' best' : ''}`}>
          {match.rank === 1 && <i className="ri-trophy-fill" />} #{match.rank} Match
        </span>
        <VesselImage vessel={v} />
      </div>
      <div className="ch-row-main">
        <h3>{v.companyName}{v.companyApprovalStatus === 'Approved' && <i className="ri-checkbox-circle-fill ch-verified" title="Verified company" />}</h3>
        <p className="ch-muted">{v.vesselType}</p>
        <p className="ch-row-cap">
          <span className="ch-row-cap-text"><i className="ri-stack-line" /> Capacity: {tons(v.capacity)}</span>
          <span className={`ch-row-status ${STATUS_DOT[v.availabilityStatus] ?? 'gray'}`}><span className={`ch-dot ${STATUS_DOT[v.availabilityStatus] ?? 'gray'}`} /> {humanize(v.availabilityStatus)}</span>
        </p>
      </div>
      <div className="ch-row-price">
        <small><i className="ri-price-tag-3-line" /> Rental Rate</small>
        <strong>{money(costs.dailyRate, costs.currency)} <span className="unit">/ day</span></strong>
      </div>
      <div className="ch-row-price">
        <small><i className="ri-truck-line" /> Mob. &amp; Demob.</small>
        <strong>{money(costs.mobilizationCost + costs.demobilizationCost, costs.currency)}</strong>
      </div>
      <div className="ch-row-actions">
        <Link className="ch-btn primary sm" to={`/charter/vessels/${v.id}`}>View Details <i className="ri-arrow-right-line" /></Link>
        {actions}
      </div>
    </article>
  );
}

/** "Booked 12 Jan 2027 → 20 Feb 2027" lines so a booked vessel never just reads Available. */
export function BookedPeriods({ periods }: { periods: { from: string; to: string }[] }) {
  if (periods.length === 0) return null;
  return (
    <p className="ch-booked"><i className="ri-calendar-event-line" /> Booked: {periods.slice(0, 3).map((p) => `${day(p.from)} → ${day(p.to)}`).join(' · ')}{periods.length > 3 ? ` +${periods.length - 3} more` : ''}</p>
  );
}

export function VesselCard({ vessel }: { vessel: CharterVessel }) {
  return (
    <article className="ch-card vessel">
      <div className="ch-card-media">
        <VesselImage vessel={vessel} />
        <span className="ch-card-status"><StatusBadge status={vessel.availabilityStatus} /></span>
      </div>
      <div className="ch-card-body">
        <p className="ch-eyebrow">{vessel.companyName}</p>
        <h3>{vessel.name}</h3>
        <p className="ch-muted">{vessel.vesselType}{tonsPart(vessel.capacity)}</p>
        <p className="ch-muted"><i className="ri-map-pin-2-line" /> {vessel.operatingArea ?? '—'}</p>
        <BookedPeriods periods={vessel.bookedPeriods} />
        <div className="ch-card-foot">
          <div><small>Daily rate</small><strong>{money(vessel.dailyRate, vessel.currency)}</strong></div>
          <Link className="ch-btn ghost sm" to={`/charter/vessels/${vessel.id}`}>View details</Link>
        </div>
      </div>
    </article>
  );
}
