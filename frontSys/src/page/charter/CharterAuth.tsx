import { useState } from 'react';
import { Link, useLocation, useNavigate, useSearchParams } from 'react-router';
import { useCharterAuth } from '../../context/CharterAuthContext';
import { useAlert } from '../../context/AlertContext';
import { formatApiError } from '../../utils/formatApiError';

type Mode = 'signin' | 'signup';

/** Real sign-in and registration against /api/auth/login and /api/auth/register. */
const CharterAuth: React.FC<{ mode: Mode }> = ({ mode }) => {
  const { login, register } = useCharterAuth();
  const alert = useAlert();
  const navigate = useNavigate();
  const location = useLocation();
  const [params] = useSearchParams();
  const from = (location.state as { from?: string } | null)?.from;

  const [type, setType] = useState<'Client' | 'Company'>(params.get('type') === 'Company' ? 'Company' : 'Client');
  const [f, setF] = useState({ email: '', password: '', displayName: '', companyName: '', phone: '', country: '' });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const set = (k: keyof typeof f, v: string) => { setF((p) => ({ ...p, [k]: v })); };

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      const user = mode === 'signin'
        ? await login(f.email.trim(), f.password)
        : await register({
            email: f.email.trim(), password: f.password, displayName: f.displayName.trim(), accountType: type,
            companyName: type === 'Company' ? f.companyName.trim() : undefined,
            phone: f.phone.trim() || undefined, country: f.country.trim() || undefined,
          });
      if (mode === 'signup') {
        alert.success(type === 'Company'
          ? 'Account created. Your company will be visible once an administrator approves it.'
          : 'Account created. You can now request quotes.');
      }
      void navigate(from ?? (user.roles.includes('Company') ? '/charter/company' : '/charter'), { replace: true });
    } catch (err) {
      setError(formatApiError(err));
    } finally {
      setBusy(false);
    }
  };

  return (
    <section className="ch-wrap">
      <div className="ch-auth ch-form-card">
        <h1>{mode === 'signin' ? 'Sign in' : 'Create your account'}</h1>
        <p className="ch-muted">{mode === 'signin' ? 'Access your requests, quotations and bookings.' : 'Charter vessels as a client, or list your fleet as a company.'}</p>

        {mode === 'signup' && (
          <div className="ch-seg" role="tablist" aria-label="Account type">
            <button type="button" role="tab" aria-selected={type === 'Client'} className={type === 'Client' ? 'on' : ''} onClick={() => { setType('Client'); }}>I need a vessel</button>
            <button type="button" role="tab" aria-selected={type === 'Company'} className={type === 'Company' ? 'on' : ''} onClick={() => { setType('Company'); }}>I own vessels</button>
          </div>
        )}

        <form onSubmit={(e) => void submit(e)} className="ch-form-grid" style={{ marginTop: mode === 'signin' ? 20 : 0 }}>
          {mode === 'signup' && (
            <label className="ch-field full"><span>Your name</span>
              <input className="ch-input" required autoComplete="name" value={f.displayName} onChange={(e) => { set('displayName', e.target.value); }} /></label>
          )}
          {mode === 'signup' && type === 'Company' && (
            <>
              <label className="ch-field full"><span>Company name</span>
                <input className="ch-input" required value={f.companyName} onChange={(e) => { set('companyName', e.target.value); }} /></label>
              <label className="ch-field"><span>Phone</span>
                <input className="ch-input" type="tel" autoComplete="tel" value={f.phone} onChange={(e) => { set('phone', e.target.value); }} /></label>
              <label className="ch-field"><span>Country</span>
                <input className="ch-input" value={f.country} onChange={(e) => { set('country', e.target.value); }} /></label>
            </>
          )}
          <label className="ch-field full"><span>Email</span>
            <input className="ch-input" type="email" required autoComplete="email" value={f.email} onChange={(e) => { set('email', e.target.value); }} /></label>
          <label className="ch-field full"><span>Password</span>
            <input className="ch-input" type="password" required minLength={6} autoComplete={mode === 'signin' ? 'current-password' : 'new-password'} value={f.password} onChange={(e) => { set('password', e.target.value); }} />
            {mode === 'signup' && <small>At least 6 characters.</small>}</label>

          {error && <div className="ch-alert full" role="alert"><i className="ri-error-warning-line" /> {error}</div>}

          <button type="submit" className="ch-btn primary lg full" disabled={busy}>
            {busy ? 'Please wait…' : mode === 'signin' ? 'Sign in' : 'Create account'}
          </button>
        </form>

        <p className="ch-muted" style={{ marginTop: 18, textAlign: 'center' }}>
          {mode === 'signin'
            ? <>New here? <Link to="/charter/signup" state={{ from }}><strong>Create an account</strong></Link></>
            : <>Already registered? <Link to="/charter/signin" state={{ from }}><strong>Sign in</strong></Link></>}
        </p>
      </div>
    </section>
  );
};

export default CharterAuth;
