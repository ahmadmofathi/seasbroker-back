import { Link } from 'react-router';
import CommonBanner from '../component/Common/Banner';
import SectionHeading from '../component/Common/SectionHeading';
import { ServiceData } from '../component/Common/Service/ServiceData';
import { useServicesContent } from '../content/servicesContent';

const Register: React.FC = () => {
  const content = useServicesContent();

  return (
    <>
      <CommonBanner heading="Register" page="Register" />
      <section id="services_page">
        <div className="container">
          <SectionHeading
            heading="Register with Seasbroker"
            para="Choose the service that fits your need. Every service has one clear form, and a dedicated team follows up on each request."
          />
          <div className="service_wrapper_top">
            <div className="row">
              {ServiceData.map((data, index) => (
                <div className="col-lg-4" key={data.heading}>
                  <div className="service-card">
                    <img src={data.img} alt={data.heading} />
                    <div className="service-caption">
                      <h3>{content.services[index]?.heading ?? data.heading}</h3>
                      <p>{data.detail}</p>
                      <Link to={data.link} className="btn btn-theme">
                        {content.services[index]?.button ?? data.button}
                      </Link>
                    </div>
                  </div>
                </div>
              ))}
            </div>
          </div>
        </div>
      </section>
    </>
  );
};

export default Register;
