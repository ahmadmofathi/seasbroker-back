import { useState } from 'react';
import { Link } from 'react-router';
import FormInput from '../Common/FormInput';

interface SignUpFormProps {
  heading: string;
}

const SignUpForm: React.FC<SignUpFormProps> = ({ heading }) => {
  const [showPassword, setShowPassword] = useState(false);
  const [showConfirmPassword, setShowConfirmPassword] = useState(false);

  const passwordField = (
    name: string,
    placeholder: string,
    visible: boolean,
    toggle: () => void,
  ) => (
    <div className="form-group" style={{ position: 'relative' }}>
      <input
        type={visible ? 'text' : 'password'}
        name={name}
        className="form-control"
        placeholder={placeholder}
        style={{ paddingRight: '2.75rem' }}
      />
      <button
        type="button"
        onClick={toggle}
        aria-label={visible ? 'Hide password' : 'Show password'}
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
        <i className={visible ? 'ri-eye-off-line' : 'ri-eye-line'} />
      </button>
    </div>
  );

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
                          name={'f_name'}
                          classes={'form-control'}
                          placeholder={'First Name'}
                        />
                      </div>
                      <div className="col-lg-12">
                        <FormInput
                          tag={'input'}
                          type={'text'}
                          name={'l_name'}
                          classes={'form-control'}
                          placeholder={'Last Name'}
                        />
                      </div>
                      <div className="col-lg-12">
                        <FormInput
                          tag={'input'}
                          type={'text'}
                          name={'user_name'}
                          classes={'form-control'}
                          placeholder={'User Name'}
                        />
                      </div>
                      <div className="col-lg-12">
                        <FormInput
                          tag={'input'}
                          type={'text'}
                          name={'email'}
                          classes={'form-control'}
                          placeholder={'Email Address'}
                        />
                      </div>
                      <div className="col-lg-12">
                        {passwordField('password', 'Password', showPassword, () =>
                          setShowPassword((v) => !v),
                        )}
                      </div>
                      <div className="col-lg-12">
                        {passwordField('c_password', 'Confirm Password', showConfirmPassword, () =>
                          setShowConfirmPassword((v) => !v),
                        )}
                      </div>
                      <div className="col-lg-12">
                        <div className="form-group form-check">
                          <input type="checkbox" className="form-check-input"
                            id="transticsCheck1" />
                          <label className="form-check-label" htmlFor="transticsCheck1">I agree
                            with Terms & Conditions</label>
                        </div>
                      </div>
                      <div className="col-lg-12">
                        <div className="submit_button">
                          <FormInput
                            name={'signup-submit'}
                            tag={'button'}
                            val={'Sign Up'}
                          />
                        </div>
                      </div>
                      <div className="col-lg-12">
                        <div className="not_remember_area">
                          <p>Already have an account? <Link to="/signIn">Login</Link></p>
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

export default SignUpForm;
