import { useState } from 'react';
import { Link, useParams } from 'react-router';
import { useCharterAuth } from '../../context/CharterAuthContext';
import { companyApi, imageUrl, openDocument, publicApi } from '../../api/charter';
import { BookedPeriods, ErrorBox, Loading, StatusBadge, VesselImage, money, useLoad } from '../../component/Charter/ui';
import { useCharterConfig } from '../../component/Charter/SearchPanel';
import { VesselSpecs } from '../../component/Charter/Specs';
import { LivePosition } from '../../component/Charter/LivePosition';
import { countryName } from '../../data/countries';

/** `as="company"` is the owner's view (any approval state, company sign-in required); otherwise the public page for approved vessels. */
const CharterVesselDetail: React.FC<{ as?: 'company' }> = ({ as }) => {
  const { id = '' } = useParams();
  const { data: v, error, loading, reload } = useLoad(() => (as ? companyApi.vessel(id) : publicApi.vessel(id)), [id, as]);
  const [shot, setShot] = useState(0);
  const { user, hasRole } = useCharterAuth();
  const { config } = useCharterConfig();

  if (loading) return <section className="ch-section"><div className="ch-wrap"><Loading /></div></section>;
  if (error || !v) return <section className="ch-section"><div className="ch-wrap"><ErrorBox message={error ?? 'Vessel not found.'} onRetry={() => void reload()} /><Link to={as ? '/charter/company' : '/charter/vessels'} className="ch-btn ghost">Back to vessels</Link></div></section>;

  const total = (days: number) => (v.dailyRate ?? 0) * days + (v.mobilizationCost ?? 0) + (v.demobilizationCost ?? 0);

  return (
    <section className="ch-section">
      <div className="ch-wrap">
        <p className="ch-muted"><Link to={as ? '/charter/company' : '/charter/vessels'}>{as ? 'My fleet' : 'Vessels'}</Link> / {v.name}</p>
        <div className="ch-detail" style={{ marginTop: 14 }}>
          <div>
            {v.imageUrls.length > 0
              ? <img className="ch-hero-img" src={imageUrl(v.imageUrls[shot])} alt={`${v.name} photo ${shot + 1}`} />
              : <VesselImage vessel={v} className="ch-hero-img" />}
            {v.imageUrls.length > 1 && (
              <div className="ch-gallery">
                {v.imageUrls.map((u, i) => (
                  <img key={u} src={imageUrl(u)} alt={`${v.name} thumbnail ${i + 1}`} className={i === shot ? 'on' : ''} onClick={() => { setShot(i); }} />
                ))}
              </div>
            )}
            <LivePosition vessel={v} owner={!!as} />
            <VesselSpecs vessel={v} fields={config?.specFields[v.vesselType] ?? []} downloadDoc={as ? (docId) => { void openDocument(v.id, docId); } : undefined} />
            {v.notes && <div className="ch-panel" style={{ marginTop: 20 }}><h3>About this vessel</h3><p style={{ margin: 0, whiteSpace: 'pre-wrap' }}>{v.notes}</p></div>}
          </div>

          <aside className="ch-panel" style={{ alignSelf: 'start' }}>
            <p className="ch-eyebrow">{v.companyName}</p>
            <h1 style={{ fontSize: '1.7rem', marginBottom: 8 }}>{v.name}</h1>
            <StatusBadge status={v.availabilityStatus} />{as && <> <StatusBadge status={v.approvalStatus} /></>}
            <BookedPeriods periods={v.bookedPeriods} />
            {as && v.approvalStatus !== 'Approved' && v.companyApprovalStatus !== 'Approved' && <p className="ch-note" style={{ marginTop: 10 }}>Hidden from the marketplace: your company is not approved yet.</p>}
            <dl className="ch-facts" style={{ marginTop: 18 }}>
              <div><dt>Type</dt><dd>{v.vesselType}</dd></div>
              <div><dt>Capacity</dt><dd>{v.capacity.toLocaleString()} t</dd></div>
              <div><dt>Operating area</dt><dd>{v.operatingArea || '—'}</dd></div>
              <div><dt>Flag</dt><dd>{v.flagCountry ? countryName(v.flagCountry) : '—'}</dd></div>
              {v.mmsi && <div><dt>MMSI</dt><dd>{v.mmsi}</dd></div>}
              <div><dt>IMO</dt><dd>{v.imoNumber || '—'}{v.imoNumber && <> · <a href={`https://www.vesselfinder.com/vessels/details/${v.imoNumber}`} target="_blank" rel="noopener noreferrer">Track live</a></>}</dd></div>
            </dl>
            <hr style={{ margin: '18px 0', borderColor: 'var(--ch-line)' }} />
            <h3>Indicative pricing</h3>
            <dl className="ch-costs">
              <div><dt>Daily rental rate</dt><dd>{money(v.dailyRate, v.currency)}</dd></div>
              <div><dt>Mobilization</dt><dd>{money(v.mobilizationCost, v.currency)}</dd></div>
              <div><dt>Demobilization</dt><dd>{money(v.demobilizationCost, v.currency)}</dd></div>
              <div className="total"><dt>Example: 10 days</dt><dd>{money(total(10), v.currency)}</dd></div>
            </dl>
            <p className="ch-muted" style={{ margin: '10px 0 16px' }}>The company confirms final figures in its quotation.</p>
            {!as && (!user || hasRole('Client')) && <Link className="ch-btn primary" style={{ width: '100%' }} to="/charter/request/new" state={{ criteria: { area: v.operatingArea ?? '', vesselType: v.vesselType, durationDays: 10, requiredCapacity: Math.min(v.capacity, 500), startDate: '' } }}>
              Request a quote for this type
            </Link>}
          </aside>
        </div>
      </div>
    </section>
  );
};

export default CharterVesselDetail;
