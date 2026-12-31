import { useState } from 'react';
import { Link, useLocation, useNavigate, useSearchParams } from 'react-router';
import { useCharterAuth } from '../../context/CharterAuthContext';
import { useAlert } from '../../context/AlertContext';
import { formatApiError } from '../../utils/formatApiError';
import { CountrySelect, PhoneField } from '../../component/Charter/CountryPhone';
import { countryByIso, toE164, validatePhone } from '../../data/countries';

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
  const [f, setF] = useState({ email: '', password: '', displayName: '', companyName: '', phone: '', country: '', projectField: '', jobRole: '' });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [showPassword, setShowPassword] = useState(false);
  const set = (k: keyof typeof f, v: string) => { setF((p) => ({ ...p, [k]: v })); };

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    if (mode === 'signup') {
      const country = countryByIso(f.country);
      const problem = !country ? 'Pick a country from the list.' : validatePhone(country, f.phone);
      if (problem) { setError(problem); return; }
    }
    setBusy(true);
    try {
      const user = mode === 'signin'
        ? await login(f.email.trim(), f.password)
        : await register({
            email: f.email.trim(), password: f.password, displayName: f.displayName.trim(), accountType: type,
            companyName: f.companyName.trim(),
            phone: toE164(countryByIso(f.country)!, f.phone), country: f.country,
            projectField: type === 'Client' ? f.projectField.trim() : undefined,
            jobRole: type === 'Client' ? f.jobRole.trim() : undefined,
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
        <p className="ch-muted">{mode === 'signin' ? 'Access your requests, quotations and bookings.' : 'Charter vessels, list your own, or do both with the same account. Pick what you want to start with.'}</p>

        {mode === 'signup' && (
          <>
            <div className="ch-seg" role="tablist" aria-label="Account type">
              <button type="button" role="tab" aria-selected={type === 'Client'} className={type === 'Client' ? 'on' : ''} onClick={() => { setType('Client'); }}>Find a vessel</button>
              <button type="button" role="tab" aria-selected={type === 'Company'} className={type === 'Company' ? 'on' : ''} onClick={() => { setType('Company'); }}>List a vessel</button>
            </div>
            <p className="ch-note" style={{ marginBottom: 16 }}>
              {type === 'Client'
                ? <><strong>Find a vessel</strong> — you need a supply boat, tug or other unit for a project. You describe the job, compare quotations and book.</>
                : <><strong>List a vessel</strong> — you own vessels and want charter requests. You add your fleet, answer quotation requests and manage bookings.</>}
            </p>
          </>
        )}

        <form onSubmit={(e) => void submit(e)} className="ch-form-grid" style={{ marginTop: mode === 'signin' ? 20 : 0 }}>
          {mode === 'signup' && (
            <label className="ch-field full"><span>Your name</span>
              <input className="ch-input" required autoComplete="name" value={f.displayName} onChange={(e) => { set('displayName', e.target.value); }} /></label>
          )}
          {mode === 'signup' && (
            <>
              <label className="ch-field full"><span>Company name *</span>
                <input className="ch-input" required value={f.companyName} onChange={(e) => { set('companyName', e.target.value); }} /></label>
              {type === 'Client' && (
                <>
                  <label className="ch-field"><span>Project or field *</span>
                    <input className="ch-input" required placeholder="e.g. Offshore drilling, Port works" value={f.projectField} onChange={(e) => { set('projectField', e.target.value); }} /></label>
                  <label className="ch-field"><span>Your role *</span>
                    <input className="ch-input" required placeholder="e.g. Procurement manager" value={f.jobRole} onChange={(e) => { set('jobRole', e.target.value); }} /></label>
                </>
              )}
              <CountrySelect required value={f.country} onChange={(iso) => { set('country', iso); }} />
              <PhoneField country={f.country} value={f.phone} onChange={(v) => { set('phone', v); }} />
            </>
          )}
          <label className="ch-field full"><span>Email</span>
            <input className="ch-input" type="email" required autoComplete="email" value={f.email} onChange={(e) => { set('email', e.target.value); }} /></label>
          <label className="ch-field full"><span>Password</span>
            <div style={{ position: 'relative' }}>
              <input className="ch-input" type={showPassword ? 'text' : 'password'} required minLength={6} autoComplete={mode === 'signin' ? 'current-password' : 'new-password'} value={f.password} onChange={(e) => { set('password', e.target.value); }} style={{ paddingRight: '2.75rem' }} />
              <button
                type="button"
                onClick={() => setShowPassword((v) => !v)}
                style={{ position: 'absolute', right: '12px', top: '50%', transform: 'translateY(-50%)', background: 'none', border: 'none', color: '#94a3b8', cursor: 'pointer', fontSize: '1.1rem', padding: 0 }}
                aria-label={showPassword ? 'Hide password' : 'Show password'}
              >
                <i className={showPassword ? 'ri-eye-off-line' : 'ri-eye-line'} />
              </button>
            </div>
            {mode === 'signup' && <small>At least 6 characters.</small>}</label>

          {mode === 'signin' && (
            <div className="full" style={{ textAlign: 'right', marginTop: -8 }}>
              <Link to="/forgot-password" className="ch-muted">Forgot password?</Link>
            </div>
          )}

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
