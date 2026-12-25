import { useState } from 'react';
import { Link } from 'react-router';
import CommonBanner from '../component/Common/Banner';
import { forgotPassword } from '../api/auth';
import { formatApiError } from '../utils/formatApiError';

const ForgotPassword: React.FC = () => {
  const [email, setEmail] = useState('');
  const [loading, setLoading] = useState(false);
  const [sent, setSent] = useState(false);
  const [error, setError] = useState('');

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setLoading(true);
    setError('');
    try {
      await forgotPassword(email.trim());
      setSent(true);
    } catch (err) {
      setError(formatApiError(err));
    } finally {
      setLoading(false);
    }
  };

  return (
    <>
      <CommonBanner heading="Forgot Password" page="Forgot Password" />
      <section id="signIn_area">
        <div className="container">
          <div className="row">
            <div className="col-lg-6 offset-lg-3 col-md-12 col-sm-12 col-12">
              <div className="user_area_wrapper">
                <h2>Reset your password</h2>
                <div className="user_area_form">
                  {sent ? (
                    <>
                      <p>
                        If an account exists for <strong>{email}</strong>, we've sent a link to reset your
                        password. Check your inbox (and spam folder) and follow the link to choose a new
                        password.
                      </p>
                      <div className="not_remember_area">
                        <p>
                          <Link to="/charter/signin">Back to sign in</Link>
                        </p>
                      </div>
                    </>
                  ) : (
                    <>
                      <p>Enter the email address you use with Seasbroker and we'll send you a reset link.</p>
                      <form onSubmit={(e) => { void handleSubmit(e); }}>
                        <div className="form-group">
                          <label htmlFor="forgot-email">Email Address</label>
                          <input
                            id="forgot-email"
                            type="email"
                            className="form-control"
                            value={email}
                            onChange={(e) => setEmail(e.target.value)}
                            placeholder="example@email.com"
                            autoComplete="email"
                            required
                          />
                        </div>
                        {error && <p className="text-danger">{error}</p>}
                        <div className="submit_button">
                          <button type="submit" className="btn btn-theme" disabled={loading}>
                            {loading ? 'Sending…' : 'Send Reset Link'}
                          </button>
                        </div>
                        <div className="not_remember_area">
                          <p>
                            Remembered it? <Link to="/charter/signin">Sign in</Link>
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

export default ForgotPassword;
