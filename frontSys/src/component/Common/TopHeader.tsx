import { Link } from "react-router";
import { useEffect, useState } from "react";
import { listCollection } from "../../api/client";

const TopHeader: React.FC = () => {
  const [phone, setPhone] = useState('+20 102 3456 789');
  const [email, setEmail] = useState('info@seasbroker.com');

  useEffect(() => {
    listCollection<{ key: string; value: string }>('settings', { page: 1, perPage: 100 })
      .then((res) => {
        (res.items || []).forEach((item) => {
          if (item.key === 'phone') setPhone(item.value);
          if (item.key === 'email') setEmail(item.value);
        });
      })
      .catch((err) => console.error('Failed to load settings in top header:', err));
  }, []);

  return (
    <>
      <div className="top-header">
        <div className="container">
          <div className="row align-items-center">
            <div className="col-lg-6 col-md-12 col-sm-12 col-12">
              <ul className="left-info">
                <li>
                  <a href={`mailto:${email}`}>
                    <i className="far fa-envelope"></i>
                    {email}
                  </a>
                </li>
                <li>
                  <a href={`tel:${phone.replace(/\s+/g, '')}`}>
                    <i className="fas fa-phone-volume"></i>
                    {phone}
                  </a>
                </li>
              </ul>
            </div>
            <div className="col-lg-6 col-md-12 col-sm-12 col-12">
              <ul className="right-info">
                <li className="mr-20">
                  <Link to="/contact">24/7 Customer Service</Link>
                </li>
                <li className="mr-20">
                  <Link to="/track_ship">Track Your Service</Link>
                </li>
              </ul>
            </div>
          </div>
        </div>
      </div>
    </>
  );
};

export default TopHeader;
