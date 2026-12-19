import { useEffect, useState } from 'react';
import { getSession, onSessionChange, type CharterUser } from '../../api/charter';

const TRIAL_MONTHS = 3;
const pad = (n: number) => String(n).padStart(2, '0');

/** API dates are UTC but may come without a zone suffix. */
const parseUtc = (v: string) => new Date(/[zZ]|[+-]\d\d:?\d\d$/.test(v) ? v : `${v}Z`).getTime();

/** End of the signed-in user's trial: 3 months from the day they registered. */
function trialEnd(user: CharterUser | undefined): number | null {
  if (user?.trialEndsAt) return parseUtc(user.trialEndsAt);
  if (!user?.created) return null; // sessions saved before trialEndsAt existed
  const d = new Date(parseUtc(user.created));
  d.setMonth(d.getMonth() + TRIAL_MONTHS);
  return d.getTime();
}

/** Countdown of the signed-in user's own free trial. Hidden when signed out or once it has ended. */
const TrialBanner: React.FC = () => {
  const [end, setEnd] = useState<number | null>(() => trialEnd(getSession()?.user));
  const [now, setNow] = useState(Date.now());

  useEffect(() => onSessionChange(() => { setEnd(trialEnd(getSession()?.user)); }), []);

  useEffect(() => {
    if (!end) return;
    const id = setInterval(() => { setNow(Date.now()); }, 1000);
    return () => { clearInterval(id); };
  }, [end]);

  if (!end || Number.isNaN(end) || end <= now) return null;
  const s = Math.floor((end - now) / 1000);
  const d = Math.floor(s / 86400);
  return (
    <div style={{ background: '#0b3d6b', color: '#fff', textAlign: 'center', padding: '6px 12px', fontSize: 14 }}>
      Your free trial ends in <strong>{d}d {pad(Math.floor(s / 3600) % 24)}h {pad(Math.floor(s / 60) % 60)}m {pad(s % 60)}s</strong>
    </div>
  );
};

export default TrialBanner;
