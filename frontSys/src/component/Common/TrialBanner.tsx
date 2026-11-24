import { useEffect, useState } from 'react';
import { listCollection } from '../../api/client';

const pad = (n: number) => String(n).padStart(2, '0');

/** Trial-period countdown; the end date comes from the admin "trial_end" setting. Hidden when unset or past. */
const TrialBanner: React.FC = () => {
  const [end, setEnd] = useState<number | null>(null);
  const [now, setNow] = useState(Date.now());

  useEffect(() => {
    listCollection<{ key: string; value: string }>('settings', { page: 1, perPage: 100 })
      .then((res) => {
        const v = res.items?.find((i) => i.key === 'trial_end')?.value;
        const t = v ? new Date(`${v}T23:59:59`).getTime() : NaN;
        setEnd(Number.isNaN(t) ? null : t);
      })
      .catch(() => {});
  }, []);

  useEffect(() => {
    if (!end) return;
    const id = setInterval(() => setNow(Date.now()), 1000);
    return () => clearInterval(id);
  }, [end]);

  if (!end || end <= now) return null;
  const s = Math.floor((end - now) / 1000);
  const d = Math.floor(s / 86400);
  return (
    <div style={{ background: '#0b3d6b', color: '#fff', textAlign: 'center', padding: '6px 12px', fontSize: 14 }}>
      Trial period — we&apos;re in beta! Ends in <strong>{d}d {pad(Math.floor(s / 3600) % 24)}h {pad(Math.floor(s / 60) % 60)}m {pad(s % 60)}s</strong>
    </div>
  );
};

export default TrialBanner;
