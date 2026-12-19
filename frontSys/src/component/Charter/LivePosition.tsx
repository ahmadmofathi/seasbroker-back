import type { CharterVessel } from '../../api/charter';

/** AIS data this old is shown as possibly out of date. */
const STALE_HOURS = 24;

const ago = (iso: string) => {
  const mins = Math.max(0, Math.round((Date.now() - Date.parse(iso.endsWith('Z') ? iso : `${iso}Z`)) / 60000));
  if (mins < 1) return 'just now';
  if (mins < 60) return `${String(mins)} min ago`;
  const h = Math.round(mins / 60);
  if (h < 48) return `${String(h)} h ago`;
  return `${String(Math.round(h / 24))} days ago`;
};

const fmt = (n: number, digits: number) => n.toFixed(digits);

/** Live AIS position of a vessel (from AISstream via our API), with a map and links to public trackers. */
export const LivePosition: React.FC<{ vessel: CharterVessel; owner?: boolean }> = ({ vessel, owner }) => {
  const p = vessel.position;
  const mmsi = vessel.mmsi;

  if (!mmsi) {
    return owner
      ? <div className="ch-panel" style={{ marginTop: 20 }}><h3><i className="ri-map-pin-line" /> Live position</h3>
          <p className="ch-muted" style={{ margin: 0 }}>Add the vessel&apos;s MMSI (Edit vessel) to show its live position here and update its current port automatically.</p></div>
      : null;
  }

  const trackers = (
    <p className="ch-muted" style={{ margin: '10px 0 0' }}>
      Also on{' '}
      <a href={`https://www.vesselfinder.com/vessels/details/${mmsi}`} target="_blank" rel="noopener noreferrer">VesselFinder</a> ·{' '}
      <a href={`https://www.marinetraffic.com/en/ais/details/ships/mmsi:${mmsi}`} target="_blank" rel="noopener noreferrer">MarineTraffic</a> ·{' '}
      <a href={`https://www.myshiptracking.com/?mmsi=${mmsi}`} target="_blank" rel="noopener noreferrer">MyShipTracking</a>
    </p>
  );

  if (!p) {
    return (
      <div className="ch-panel" style={{ marginTop: 20 }}>
        <h3><i className="ri-map-pin-line" /> Live position</h3>
        <p className="ch-muted" style={{ margin: 0 }}>MMSI {mmsi}: waiting for the first AIS report. Positions appear when the vessel is in range of a coastal AIS station.</p>
        {trackers}
      </div>
    );
  }

  const { latitude: lat, longitude: lon } = p;
  const bbox = [lon - 0.25, lat - 0.15, lon + 0.25, lat + 0.15].map((n) => fmt(n, 4)).join(',');
  const stale = Date.now() - Date.parse(p.at.endsWith('Z') ? p.at : `${p.at}Z`) > STALE_HOURS * 3600_000;
  const near = p.nearestPort && p.nearestPortKm != null
    ? (p.nearestPortKm <= 25 ? `In or near ${p.nearestPort}` : `${String(Math.round(p.nearestPortKm))} km from ${p.nearestPort}`)
    : null;

  return (
    <div className="ch-panel" style={{ marginTop: 20 }}>
      <h3><i className="ri-map-pin-line" /> Live position</h3>
      <iframe
        title={`${vessel.name} position map`}
        src={`https://www.openstreetmap.org/export/embed.html?bbox=${bbox}&layer=mapnik&marker=${fmt(lat, 5)},${fmt(lon, 5)}`}
        style={{ width: '100%', height: 280, border: 0, borderRadius: 8 }}
        loading="lazy"
      />
      <dl className="ch-facts" style={{ marginTop: 12 }}>
        {near && <div><dt>Location</dt><dd>{near}{p.nearestPortCountry ? `, ${p.nearestPortCountry}` : ''}</dd></div>}
        <div><dt>Coordinates</dt><dd>{fmt(lat, 4)}, {fmt(lon, 4)}</dd></div>
        <div><dt>Speed</dt><dd>{p.speedKnots != null ? `${fmt(p.speedKnots, 1)} kn` : '—'}{p.courseDegrees != null ? ` · course ${String(Math.round(p.courseDegrees))}°` : ''}</dd></div>
        <div><dt>Last AIS report</dt><dd>{ago(p.at)}{stale && <> · <span style={{ color: '#b45309' }}>may be out of date</span></>}</dd></div>
      </dl>
      {trackers}
    </div>
  );
};
