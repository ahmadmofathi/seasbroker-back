import { useState } from 'react';

interface Tracker {
  name: string;
  description: string;
  href: (query: string) => string;
}

/**
 * Free public vessel-tracking services. We don't call their APIs — we open their
 * own search pages in a new tab, so there are no keys, quotas or costs involved.
 */
const TRACKERS: Tracker[] = [
  {
    name: 'VesselFinder',
    description: 'Live AIS positions, routes and port calls.',
    href: (q) =>
      q
        ? `https://www.vesselfinder.com/vessels?name=${encodeURIComponent(q)}`
        : 'https://www.vesselfinder.com/',
  },
  {
    name: 'MarineTraffic',
    description: 'Global vessel tracking and maritime intelligence.',
    href: (q) =>
      q
        ? `https://www.marinetraffic.com/en/ais/index/search/all?keyword=${encodeURIComponent(q)}`
        : 'https://www.marinetraffic.com/',
  },
  {
    name: 'MyShipTracking',
    description: 'Free vessel and MMSI lookup.',
    href: (q) =>
      q
        ? `https://www.myshiptracking.com/?mmsi=${encodeURIComponent(q)}`
        : 'https://www.myshiptracking.com/',
  },
  {
    name: 'ShipInfo',
    description: 'Vessel details and registry information.',
    href: () => 'https://shipinfo.net/',
  },
];

const ShipTrackingLinks: React.FC = () => {
  const [query, setQuery] = useState('');
  const trimmed = query.trim();

  return (
    <section id="ship_tracking_links" style={{ padding: '60px 0' }}>
      <div className="container">
        <div className="row">
          <div className="col-lg-8 offset-lg-2 col-md-12 col-sm-12 col-12">
            <h3 style={{ marginBottom: '8px' }}>Track a vessel on live maps</h3>
            <p style={{ marginBottom: '20px' }}>
              Looking for a ship's live position rather than a request? Enter the vessel name, IMO or
              MMSI and open it on one of these free tracking services.
            </p>
            <div className="form-group">
              <label htmlFor="vessel-query">Vessel Name / IMO / MMSI</label>
              <input
                id="vessel-query"
                type="text"
                className="form-control"
                value={query}
                onChange={(e) => setQuery(e.target.value)}
                placeholder="e.g. EVER GIVEN or 9811000"
              />
            </div>
            <div className="row" style={{ marginTop: '16px' }}>
              {TRACKERS.map((tracker) => (
                <div className="col-lg-3 col-md-6 col-sm-6 col-12" key={tracker.name}>
                  <a
                    href={tracker.href(trimmed)}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="btn btn-theme"
                    style={{ display: 'block', marginBottom: '12px', textAlign: 'center' }}
                    title={tracker.description}
                  >
                    {tracker.name}
                  </a>
                </div>
              ))}
            </div>
            <p style={{ fontSize: '0.9rem', marginTop: '8px' }}>
              These links open external websites in a new tab. Availability and data are provided by
              each service.
            </p>
          </div>
        </div>
      </div>
    </section>
  );
};

export default ShipTrackingLinks;
