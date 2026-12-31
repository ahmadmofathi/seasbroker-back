import { useState } from 'react';
import { Link, useLocation } from 'react-router';
import { useCharterAuth } from '../../context/CharterAuthContext';

interface Step { label: string; to: string; match: (p: string) => boolean }

const CLIENT: Step[] = [
  { label: 'Create account', to: '/charter/signup', match: (p) => p.startsWith('/charter/sign') },
  { label: 'Describe the job', to: '/charter', match: (p) => p === '/charter' || p.startsWith('/charter/request/new') },
  { label: 'Compare quotations', to: '/charter/my-requests', match: (p) => p.startsWith('/charter/my-requests') || p.startsWith('/charter/requests') || p.startsWith('/charter/vessels') },
  { label: 'Book', to: '/charter/my-requests', match: (p) => p.startsWith('/charter/bookings') },
];

const OWNER: Step[] = [
  { label: 'Create account', to: '/charter/signup?type=Company', match: (p) => p.startsWith('/charter/sign') },
  { label: 'Register vessels', to: '/charter/company', match: (p) => p === '/charter/company' },
  { label: 'Get approved', to: '/charter/company', match: () => false },
  { label: 'Answer quotations', to: '/charter/company', match: () => false },
  { label: 'Run bookings', to: '/charter/company', match: (p) => p.startsWith('/charter/company/bookings') },
];

const SEEN = 'seasbroker_charter_welcome_seen';

/** Shows where the user is in the journey, with a one-time welcome that says what to do now. */
const JourneyBar: React.FC = () => {
  const { user, hasRole } = useCharterAuth();
  const { pathname } = useLocation();
  const [welcome, setWelcome] = useState(() => { try { return !localStorage.getItem(SEEN); } catch { return false; } });

  // Visitors see no step bar; it appears after sign-in. Admins don't take part in the journey.
  if (!user || hasRole('Superuser')) return null;
  // An account that does both sees the steps of the side it is on.
  const owner = hasRole('Company') && (!hasRole('Client') || /^\/charter\/company(\/|$)/.test(pathname));
  const steps = owner ? OWNER : CLIENT;
  const found = steps.findIndex((s) => s.match(pathname));
  // Signed-in users are past "Create account"; signed-out visitors are on it.
  const now = found >= 0 ? found : user ? 1 : 0;

  const dismiss = () => { setWelcome(false); try { localStorage.setItem(SEEN, '1'); } catch { /* storage unavailable: it just shows again */ } };
  const next = !user ? 'Create an account to get started.'
    : owner ? 'Next: register your vessels with their technical data and certificates, then wait for approval.'
    : 'Next: describe the job (area, duration, vessel type) to get ranked vessels and request quotations.';

  return (
    <div className="ch-journey" role="navigation" aria-label="Your progress">
      <div className="ch-wrap">
        <ol>
          {steps.map((s, i) => (
            <li key={s.label} className={i < now ? 'done' : i === now ? 'now' : ''} aria-current={i === now ? 'step' : undefined}>
              <b>{i < now ? '✓' : i + 1}</b><Link to={s.to} style={{ color: 'inherit' }}>{s.label}</Link>
            </li>
          ))}
        </ol>
        {welcome && (
          <div className="ch-welcome">
            <span><strong>Welcome{user?.displayName ? `, ${user.displayName}` : ''}.</strong> {next}</span>
            <button type="button" className="ch-link" onClick={dismiss}>Got it</button>
          </div>
        )}
      </div>
    </div>
  );
};

export default JourneyBar;
