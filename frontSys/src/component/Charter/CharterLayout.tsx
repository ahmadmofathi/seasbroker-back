import { useState } from 'react';
import { Link, NavLink, Outlet, useNavigate } from 'react-router';
import logo from '../../assets/img/Logo_trans.png';
import '../../assets/css/charter.css';
import { useAlert } from '../../context/AlertContext';
import { useCharterAuth } from '../../context/CharterAuthContext';
import NotificationBell from './NotificationBell';
import JourneyBar from './JourneyBar';
import TrialBanner from '../Common/TrialBanner';

/** Own header per the charter design: Home, Companies, Requests, Reports and the Get a Quote CTA. */
const CharterLayout: React.FC = () => {
  const [open, setOpen] = useState(false);
  const { user, hasRole, logout } = useCharterAuth();
  const navigate = useNavigate();
  const alert = useAlert();
  const close = () => { setOpen(false); };
  const signOut = async () => {
    if (!(await alert.confirm({ title: 'Sign out', message: 'Are you sure you want to sign out?', confirmText: 'Sign out' }))) return;
    logout(); close(); void navigate('/charter');
  };

  // Only show what this account may actually use: clients request, companies manage a fleet, admins see reports.
  const isClient = hasRole('Client');
  const canRequest = !user || isClient;
  const link = ({ isActive }: { isActive: boolean }) => (isActive ? 'active' : undefined);

  return (
    <div className="ch-app">
      <TrialBanner />
      <header className={`ch-header${open ? ' open' : ''}`}>
        <div className="ch-wrap ch-header-in">
          <Link to="/charter" className="ch-brand" onClick={close}>
            <img src={logo} alt="" />
            <span>Seasbroker</span>
          </Link>
          <button type="button" className="ch-burger" aria-label="Toggle menu" aria-expanded={open} onClick={() => { setOpen(!open); }}>
            <i className={open ? 'ri-close-line' : 'ri-menu-line'} />
          </button>
          <nav className="ch-nav" aria-label="Chartering">
            <Link to="/" onClick={close} title="Back to the Seasbroker website"><i className="ri-arrow-left-s-line" />Main site</Link>
            <NavLink to="/charter" end className={link} onClick={close}>Chartering</NavLink>
            <NavLink to="/charter/companies" className={link} onClick={close}>Companies</NavLink>
            <NavLink to="/charter/vessels" className={link} onClick={close}>Vessels</NavLink>
            {isClient && <NavLink to="/charter/my-requests" className={link} onClick={close}>Requests</NavLink>}
            {hasRole('Company') && <NavLink to="/charter/company" className={link} onClick={close}>My Fleet</NavLink>}
            {/* Admin-only: clients and companies only ever see their own data. */}
            {hasRole('Superuser') && <Link to="/admin/charter" onClick={close}>Reports</Link>}
          </nav>
          <div className="ch-header-right">
            {user ? (
              <>
                <NotificationBell />
                <span className="ch-user" title={user.email}>{user.displayName ?? user.email}</span>
                <button type="button" className="ch-btn ghost sm" onClick={() => { void signOut(); }}>Sign out</button>
              </>
            ) : (
              <>
                <Link to="/charter/signin" className="ch-btn ghost sm" onClick={close}>Sign in</Link>
                <Link to="/charter/signup" className="ch-btn ghost sm" onClick={close} title="Find a vessel for a job, or list the vessels you own">Register</Link>
              </>
            )}
            {canRequest && <Link to="/charter/request/new" className="ch-btn primary sm" onClick={close}>Get a Quote</Link>}
          </div>
        </div>
      </header>

      <JourneyBar />
      <main className="ch-main"><Outlet /></main>

      <footer className="ch-footer">
        <div className="ch-wrap ch-footer-in">
          <span>© Seasbroker — maritime chartering marketplace</span>
          <span><Link to="/">Main website</Link> · <Link to="/contact">Contact</Link></span>
        </div>
      </footer>
    </div>
  );
};

export default CharterLayout;
