import { useState } from 'react';
import { useSearchParams } from 'react-router';
import { publicApi } from '../../api/charter';
import { useCharterConfig } from '../../component/Charter/SearchPanel';
import { Empty, ErrorBox, Loading, Pager, VesselCard, useLoad, todayIso } from '../../component/Charter/ui';

/** Public vessel listing with filters; with dates set, the status badge reflects that period. */
const CharterVessels: React.FC = () => {
  const { config } = useCharterConfig();
  const [params, setParams] = useSearchParams();
  const [page, setPage] = useState(1);

  const area = params.get('area') ?? '';
  const vesselType = params.get('type') ?? '';
  const status = params.get('status') ?? '';
  const startDate = params.get('start') ?? '';
  const durationDays = params.get('days') ?? '';
  const companyId = params.get('company') ?? '';

  const { data, error, loading, reload } = useLoad(
    () => publicApi.vessels({
      area, vesselType, status, companyId, page, perPage: 12,
      startDate: startDate || undefined, durationDays: startDate && durationDays ? Number(durationDays) : undefined,
    }),
    [area, vesselType, status, startDate, durationDays, companyId, page],
  );

  const set = (k: string, v: string) => {
    const next = new URLSearchParams(params);
    if (v) next.set(k, v); else next.delete(k);
    if (k === 'start' && v && !next.get('days')) next.set('days', '7');
    setParams(next, { replace: true });
    setPage(1);
  };

  return (
    <section className="ch-section">
      <div className="ch-wrap">
        <div className="ch-section-head">
          <div><p className="ch-eyebrow">Fleet</p><h2>Vessel listing</h2><p>Approved supply boats and tugboats from registered companies.</p></div>
        </div>

        <div className="ch-search" style={{ marginTop: 0, marginBottom: 24 }}>
          <div className="ch-search-grid" style={{ gridTemplateColumns: 'repeat(auto-fit, minmax(170px, 1fr))' }}>
            <label className="ch-field"><span>Area</span>
              <select className="ch-input" value={area} onChange={(e) => { set('area', e.target.value); }}>
                <option value="">All areas</option>
                {config?.areas.map((a) => <option key={a.name}>{a.name}</option>)}
              </select></label>
            <label className="ch-field"><span>Type</span>
              <select className="ch-input" value={vesselType} onChange={(e) => { set('type', e.target.value); }}>
                <option value="">All types</option><option>Supply Boat</option><option>Tugboat</option>
              </select></label>
            <label className="ch-field"><span>Status</span>
              <select className="ch-input" value={status} onChange={(e) => { set('status', e.target.value); }}>
                <option value="">Any status</option><option value="Available">Available</option><option value="Busy">Busy</option><option value="UnderMaintenance">Under maintenance</option>
              </select></label>
            <label className="ch-field"><span>Available from</span>
              <input className="ch-input" type="date" min={todayIso()} value={startDate} onChange={(e) => { set('start', e.target.value); }} /></label>
            <label className="ch-field"><span>For (days)</span>
              <input className="ch-input" type="number" min={1} max={365} value={durationDays} disabled={!startDate} onChange={(e) => { set('days', e.target.value); }} /></label>
          </div>
        </div>

        {loading && <Loading />}
        {error && <ErrorBox message={error} onRetry={() => void reload()} />}
        {data && (data.items.length === 0
          ? <Empty title="No vessels match these filters">Clear a filter or try another area.</Empty>
          : <>
              <p className="ch-muted" style={{ marginBottom: 14 }}>{data.totalItems} vessel{data.totalItems === 1 ? '' : 's'}</p>
              <div className="ch-grid">{data.items.map((v) => <VesselCard key={v.id} vessel={v} />)}</div>
              <Pager page={data.page} totalPages={data.totalPages} onPage={setPage} />
            </>)}
      </div>
    </section>
  );
};

export default CharterVessels;
