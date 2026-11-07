import { Link } from 'react-router';

const Banner: React.FC = () => {
  return (
    <>
      <section id="homeTwo_banner">
        <div className="banner-slider-two">
          <div className="banner-item-two banner-two-img-one">
            <div className="container">
              <div className="banner_two_inner">
                <div className="row">
                  <div className="col-12 col-md-12 col-sm-12">
                    <div className="banner-text-two">
                      <h1>Reliable Shipping, Every Time</h1>
                      <p>Streamlining international trade with efficient and reliable logistics. Let us handle the complexities while you focus on your business.</p>
                      <a className="btn btn-theme" href="#home_two_service" >Get A Quote</a>
                      <Link className="btn btn-theme" to="/charter" style={{ marginLeft: 12 }}>Charter a Vessel</Link>
                    </div>
                  </div>
                </div>
              </div>
            </div>
          </div>
        </div>
      </section>
    </>
  );
};

export default Banner;
