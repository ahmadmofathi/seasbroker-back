import { Link } from 'react-router';
import { publicApi } from '../../api/charter';
import type { CharterVessel } from '../../api/charter';
import { Empty, ErrorBox, Loading, useLoad } from '../../component/Charter/ui';

interface Group { id: string; name: string; vessels: CharterVessel[] }

/** Companies are derived from their approved vessels - only companies with a listed fleet appear. */
const CharterCompanies: React.FC = () => {
  const { data, error, loading, reload } = useLoad(() => publicApi.vessels({ perPage: 100 }), []);

  const groups: Group[] = [];
  data?.items.forEach((v) => {
    if (!v.companyId) return;
    let g = groups.find((x) => x.id === v.companyId);
    if (!g) { g = { id: v.companyId, name: v.companyName ?? 'Company', vessels: [] }; groups.push(g); }
    g.vessels.push(v);
  });
  groups.sort((a, b) => a.name.localeCompare(b.name));

  return (
    <section className="ch-section">
      <div className="ch-wrap">
        <div className="ch-section-head"><div><p className="ch-eyebrow">Marketplace</p><h2>Companies</h2><p>Approved vessel-owning companies and their fleets.</p></div></div>
        {loading && <Loading />}
        {error && <ErrorBox message={error} onRetry={() => void reload()} />}
        {data && groups.length === 0 && <Empty icon="ri-building-line" title="No companies listed yet" />}
        <div className="ch-grid">
          {groups.map((g) => {
            const available = g.vessels.filter((v) => v.status === 'Available').length;
            const areas = [...new Set(g.vessels.map((v) => v.operatingArea).filter(Boolean))];
            return (
              <article className="ch-panel" key={g.id}>
                <p className="ch-eyebrow">Approved company</p>
                <h3 style={{ fontSize: '1.2rem' }}>{g.name}</h3>
                <dl className="ch-facts" style={{ margin: '14px 0' }}>
                  <div><dt>Vessels</dt><dd>{g.vessels.length}</dd></div>
                  <div><dt>Available now</dt><dd>{available}</dd></div>
                  <div className="full" style={{ gridColumn: '1 / -1' }}><dt>Operating areas</dt><dd>{areas.join(', ') || '—'}</dd></div>
                </dl>
                <Link className="ch-btn ghost sm" to={`/charter/vessels?company=${g.id}`}>View fleet</Link>
              </article>
            );
          })}
        </div>
      </div>
    </section>
  );
};

export default CharterCompanies;
