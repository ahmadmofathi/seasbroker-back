import type { CharterVessel, SpecField } from '../../api/charter';
import { countryName } from '../../data/countries';
import { day } from './ui';

const fmt = (f: SpecField, v: string | number | boolean): string =>
  f.kind === 'bool' ? (v ? 'Yes' : 'No') : `${typeof v === 'number' ? v.toLocaleString() : v}${f.unit ? ` ${f.unit}` : ''}`;

/** Technical data for the vessel's type, plus the data every vessel carries, then its documents. */
export const VesselSpecs: React.FC<{ vessel: CharterVessel; fields: SpecField[]; downloadDoc?: (docId: string) => void }> = ({ vessel, fields, downloadDoc }) => {
  const rows = fields.filter((f) => vessel.specs[f.key] !== undefined && vessel.specs[f.key] !== '');
  const general: [string, string | number | null | undefined][] = [
    ['Year built', vessel.yearBuilt], ['Class society', vessel.classSociety], ['Crew', vessel.crewCount],
    ['Current location', vessel.currentPort], ['Flag', vessel.flagCountry ? countryName(vessel.flagCountry) : null],
  ];

  return (
    <>
      <div className="ch-panel" style={{ marginTop: 20 }}>
        <h3>Technical specifications</h3>
        {rows.length === 0 && general.every(([, v]) => v == null || v === '')
          ? <p className="ch-muted" style={{ margin: 0 }}>The owner has not added technical data yet.</p>
          : <dl className="ch-specs">
              {general.filter(([, v]) => v != null && v !== '').map(([k, v]) => <div key={k}><dt>{k}</dt><dd>{v}</dd></div>)}
              {rows.map((f) => <div key={f.key}><dt>{f.label}</dt><dd>{fmt(f, vessel.specs[f.key])}</dd></div>)}
            </dl>}
      </div>

      {vessel.documents.length > 0 && (
        <div className="ch-panel" style={{ marginTop: 20 }}>
          <h3>Certificates &amp; insurance</h3>
          <dl className="ch-specs">
            {vessel.documents.map((d) => (
              <div key={d.id}>
                <dt>{d.docType}</dt>
                <dd>
                  {d.expired ? <span className="ch-badge red">Expired</span> : d.expiringSoon ? <span className="ch-badge amber">Expires soon</span> : null}{' '}
                  {day(d.expiresOn)}
                  {downloadDoc && <> · <button type="button" className="ch-link" onClick={() => { downloadDoc(d.id); }}>PDF</button></>}
                </dd>
              </div>
            ))}
          </dl>
        </div>
      )}
    </>
  );
};
