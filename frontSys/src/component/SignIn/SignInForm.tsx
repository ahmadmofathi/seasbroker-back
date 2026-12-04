import React, { useState } from 'react'
import { Link } from 'react-router';
import FormInput from '../Common/FormInput'

interface SignInFormProps {
  heading: string;
};

const SignInForm: React.FC<SignInFormProps> = ({ heading }) => {
  const [showPassword, setShowPassword] = useState(false);

  return (
    <>
      <section id="signIn_area">
        <div className="container">
          <div className="row">
            <div className="col-lg-6 offset-lg-3 col-md-12 col-sm-12 col-12">
              <div className="user_area_wrapper">
                <h2>{heading}</h2>
                <div className="user_area_form ">
                  <form action="#!" id="form_signIn">
                    <div className="row">
                      <div className="col-lg-12">
                        <FormInput
                          tag={'input'}
                          type={'text'}
                          name={'email'}
                          classes={'form-control'}
                          placeholder={'Username or Email'}
                        />
                      </div>
                      <div className="col-lg-12">
                        <div className="form-group" style={{ position: 'relative' }}>
                          <input
                            type={showPassword ? 'text' : 'password'}
                            name="password"
                            className="form-control"
                            placeholder="Password"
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
                      </div>
                      <div className="col-lg-12">
                        <div className="form-group form-check">
                          <input type="checkbox" className="form-check-input"
                            id="transticsCheck1" />
                          <label className="form-check-label" htmlFor="transticsCheck1">Remember
                            me</label>
                          <Link to="/forgot-password" style={{ float: 'right' }}>Forgot password?</Link>
                        </div>
                      </div>
                      <div className="col-lg-12">
                        <div className="submit_button">
                          <FormInput
                            name='signin-submit'
                            tag={'button'}
                            val={'Sign In'}
                          />
                        </div>
                      </div>
                      <div className="col-lg-12">
                        <div className="not_remember_area">
                          <p>Not a member? <Link to="/signup">Sign Up</Link></p>
                        </div>
                      </div>
                    </div>
                  </form>
                </div>
              </div>
            </div>
          </div>
        </div>
      </section>
    </>
  )
};

export default SignInForm;
