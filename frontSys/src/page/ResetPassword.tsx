import { useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import CommonBanner from '../component/Common/Banner';
import { resetPassword } from '../api/auth';
import { formatApiError } from '../utils/formatApiError';

const ResetPassword: React.FC = () => {
  const [searchParams] = useSearchParams();
  const email = searchParams.get('email') ?? '';
  const token = searchParams.get('token') ?? '';

  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [loading, setLoading] = useState(false);
  const [done, setDone] = useState(false);
  const [error, setError] = useState('');

  const linkIsValid = Boolean(email && token);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError('');

    if (newPassword.length < 6) {
      setError('Your new password must be at least 6 characters long.');
      return;
    }

    if (newPassword !== confirmPassword) {
      setError('The two passwords do not match.');
      return;
    }

    setLoading(true);
    try {
      await resetPassword(email, token, newPassword);
      setDone(true);
    } catch (err) {
      setError(formatApiError(err));
    } finally {
      setLoading(false);
    }
  };

  const passwordInput = (
    id: string,
    value: string,
    onChange: (value: string) => void,
    placeholder: string,
    autoComplete: string,
  ) => (
    <div style={{ position: 'relative' }}>
      <input
        id={id}
        type={showPassword ? 'text' : 'password'}
        className="form-control"
        value={value}
        onChange={(e) => onChange(e.target.value)}
        placeholder={placeholder}
        autoComplete={autoComplete}
        required
        style={{ paddingRight: '2.75rem' }}
      />
      <button
        type="button"
        onClick={() => setShowPassword((v) => !v)}
        aria-label={showPassword ? 'Hide password' : 'Show password'}
        style={{
          position: 'absolute',
          right: '12px',
          top: '50%',
          transform: 'translateY(-50%)',
          background: 'none',
          border: 'none',
          color: '#64748b',
          cursor: 'pointer',
        }}
      >
        <i className={showPassword ? 'ri-eye-off-line' : 'ri-eye-line'} />
      </button>
    </div>
  );

  return (
    <>
      <CommonBanner heading="Reset Password" page="Reset Password" />
      <section id="signIn_area">
        <div className="container">
          <div className="row">
            <div className="col-lg-6 offset-lg-3 col-md-12 col-sm-12 col-12">
              <div className="user_area_wrapper">
                <h2>Choose a new password</h2>
                <div className="user_area_form">
                  {!linkIsValid ? (
                    <>
                      <p>
                        This password reset link is invalid or incomplete. Please request a new link and
                        try again.
                      </p>
                      <div className="not_remember_area">
                        <p>
                          <Link to="/forgot-password">Request a new link</Link>
                        </p>
                      </div>
                    </>
                  ) : done ? (
                    <>
                      <p>Your password has been reset. You can now sign in with your new password.</p>
                      <div className="not_remember_area">
                        <p>
                          <Link to="/charter/signin">Go to sign in</Link>
                        </p>
                      </div>
                    </>
                  ) : (
                    <>
                      <p>
                        Choose a new password for <strong>{email}</strong>.
                      </p>
                      <form onSubmit={(e) => { void handleSubmit(e); }}>
                        <div className="form-group">
                          <label htmlFor="new-password">New Password</label>
                          {passwordInput(
                            'new-password',
                            newPassword,
                            setNewPassword,
                            'At least 6 characters',
                            'new-password',
                          )}
                        </div>
                        <div className="form-group">
                          <label htmlFor="confirm-password">Confirm New Password</label>
                          {passwordInput(
                            'confirm-password',
                            confirmPassword,
                            setConfirmPassword,
                            'Repeat the new password',
                            'new-password',
                          )}
                        </div>
                        {error && <p className="text-danger">{error}</p>}
                        <div className="submit_button">
                          <button type="submit" className="btn btn-theme" disabled={loading}>
                            {loading ? 'Saving…' : 'Reset Password'}
                          </button>
                        </div>
                        <div className="not_remember_area">
                          <p>
                            <Link to="/forgot-password">Need a new link?</Link>
                          </p>
                        </div>
                      </form>
                    </>
                  )}
                </div>
              </div>
            </div>
          </div>
        </div>
      </section>
    </>
  );
};

export default ResetPassword;
