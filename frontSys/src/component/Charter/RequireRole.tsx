import { Link, Outlet, useLocation } from 'react-router';
import { useCharterAuth } from '../../context/CharterAuthContext';
import type { CharterRole } from '../../api/charter';

/** UX guard only - the backend enforces the same rules on every endpoint. */
const RequireRole: React.FC<{ role: CharterRole }> = ({ role }) => {
  const { user, hasRole } = useCharterAuth();
  const location = useLocation();

  if (!user) {
    return (
      <section className="ch-wrap" style={{ padding: '56px 0' }}>
        <div className="ch-form-card" style={{ maxWidth: 520, margin: '0 auto', textAlign: 'center' }}>
          <h1 style={{ fontSize: '1.5rem' }}>Please sign in</h1>
          <p className="ch-muted" style={{ margin: '10px 0 20px' }}>You need to be signed in to view this page.</p>
          <Link className="ch-btn primary" to="/charter/signin" state={{ from: location.pathname }}>Sign in</Link>
        </div>
      </section>
    );
  }

  if (!hasRole(role)) {
    return (
      <section className="ch-wrap" style={{ padding: '56px 0' }}>
        <div className="ch-form-card" style={{ maxWidth: 520, margin: '0 auto', textAlign: 'center' }}>
          <h1 style={{ fontSize: '1.5rem' }}>Not available for your account</h1>
          <p className="ch-muted" style={{ margin: '10px 0 20px' }}>This page is for {role.toLowerCase()} accounts.</p>
          <Link className="ch-btn ghost" to="/charter">Back to chartering</Link>
        </div>
      </section>
    );
  }

  return <Outlet />;
};

export default RequireRole;
