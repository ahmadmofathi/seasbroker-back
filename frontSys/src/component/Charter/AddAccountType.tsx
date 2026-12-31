import { useState } from 'react';
import { Link } from 'react-router';
import { addAccountType } from '../../api/charter';
import { useAlert } from '../../context/AlertContext';
import { useCharterAuth } from '../../context/CharterAuthContext';
import { formatApiError } from '../../utils/formatApiError';

/** Turns on the other side of the signed-in account, so one email can both charter and list vessels. */
const AddAccountType: React.FC<{ type: 'Client' | 'Company' }> = ({ type }) => {
  const { hasRole } = useCharterAuth();
  const alert = useAlert();
  const [f, setF] = useState({ companyName: '', projectField: '', jobRole: '' });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const set = (k: keyof typeof f, v: string) => { setF((p) => ({ ...p, [k]: v })); };
  const listing = type === 'Company';

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      // The new role re-renders the page behind this form, so nothing is left to do here afterwards.
      await addAccountType(listing
        ? { accountType: type, companyName: f.companyName.trim() }
        : { accountType: type, projectField: f.projectField.trim(), jobRole: f.jobRole.trim() });
      alert.success(listing
        ? 'You can now add your vessels. They are listed once an administrator approves your company.'
        : 'You can now request vessels with this account.');
    } catch (err) {
      setError(formatApiError(err));
      setBusy(false);
    }
  };

  if (hasRole('Superuser')) {
    return (
      <section className="ch-wrap" style={{ padding: '56px 0' }}>
        <div className="ch-form-card" style={{ maxWidth: 520, margin: '0 auto', textAlign: 'center' }}>
          <h1 style={{ fontSize: '1.5rem' }}>Not available for administrators</h1>
          <p className="ch-muted" style={{ margin: '10px 0 20px' }}>Use the admin reports instead.</p>
          <Link className="ch-btn ghost" to="/admin/charter">Open the admin reports</Link>
        </div>
      </section>
    );
  }

  return (
    <section className="ch-wrap" style={{ padding: '40px 0' }}>
      <form className="ch-form-card" style={{ maxWidth: 560, margin: '0 auto' }} onSubmit={(e) => void submit(e)}>
        <h1 style={{ fontSize: '1.6rem' }}>{listing ? 'List your vessels' : 'Charter a vessel'}</h1>
        <p className="ch-muted" style={{ margin: '10px 0 22px' }}>
          {listing
            ? 'Use this same account to list the vessels you own. Your requests and bookings stay as they are.'
            : 'Use this same account to request vessels from other companies. Your fleet stays as it is.'}
        </p>
        <div className="ch-form-grid">
          {listing ? (
            <label className="ch-field full"><span>Company name *</span>
              <input className="ch-input" required maxLength={200} value={f.companyName} onChange={(e) => { set('companyName', e.target.value); }} /></label>
          ) : (
            <>
              <label className="ch-field"><span>Project or field *</span>
                <input className="ch-input" required placeholder="e.g. Offshore drilling, Port works" value={f.projectField} onChange={(e) => { set('projectField', e.target.value); }} /></label>
              <label className="ch-field"><span>Your role *</span>
                <input className="ch-input" required placeholder="e.g. Procurement manager" value={f.jobRole} onChange={(e) => { set('jobRole', e.target.value); }} /></label>
            </>
          )}
          {error && <div className="ch-alert full" role="alert"><i className="ri-error-warning-line" /> {error}</div>}
          <button type="submit" className="ch-btn primary lg full" disabled={busy}>{busy ? 'Please wait…' : 'Continue'}</button>
        </div>
      </form>
    </section>
  );
};

export default AddAccountType;
