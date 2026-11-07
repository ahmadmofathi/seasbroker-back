import { useState } from 'react';
import { Link } from 'react-router';
import { publicApi } from '../../api/charter';
import type { CharterMatch, SearchCriteria } from '../../api/charter';
import SearchPanel, { emptyCriteria } from '../../component/Charter/SearchPanel';
import { useQuoteFlow } from '../../component/Charter/useQuoteFlow';
import { Empty, ErrorBox, Loading, MatchCard, VesselCard, useLoad } from '../../component/Charter/ui';
import { formatApiError } from '../../utils/formatApiError';

const STEPS = [
  { icon: 'ri-search-eye-line', title: 'Describe the job', text: 'Pick the area, duration, capacity and vessel type.' },
  { icon: 'ri-medal-line', title: 'Get ranked matches', text: 'We score approved, available vessels and explain every recommendation.' },
  { icon: 'ri-file-list-3-line', title: 'Compare quotations', text: 'Ask companies for a formal quote and compare the full cost breakdown.' },
  { icon: 'ri-ship-line', title: 'Book the vessel', text: 'Accept a quotation and the vessel is reserved for your dates.' },
];

const CharterHome: React.FC = () => {
  const [criteria, setCriteria] = useState<SearchCriteria>(emptyCriteria());
  const [searched, setSearched] = useState<SearchCriteria | null>(null);
  const [results, setResults] = useState<CharterMatch[] | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const { start, busyVessel } = useQuoteFlow();
  const featured = useLoad(() => publicApi.vessels({ perPage: 3 }), []);

  const search = async () => {
    setBusy(true);
    setError(null);
    try {
      setResults(await publicApi.preview(criteria));
      setSearched(criteria);
    } catch (e) {
      setResults(null);
      setError(formatApiError(e));
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <section className="ch-hero">
        <div className="ch-wrap">
          <p className="ch-eyebrow">Vessel Chartering</p>
          <h1>Charter the right <em>supply boat or tug</em> in minutes</h1>
          <p className="lead">Tell us what you need. We rank registered, approved vessels that are actually free on your dates — with the full cost shown up front.</p>
          <SearchPanel value={criteria} onChange={setCriteria} onSubmit={() => void search()} busy={busy} />
        </div>
      </section>

      <section className="ch-section" aria-live="polite">
        <div className="ch-wrap">
          {error && <ErrorBox message={error} onRetry={() => void search()} />}
          {busy && <Loading label="Ranking vessels…" />}

          {!busy && results && searched && (
            <>
              <div className="ch-section-head">
                <div>
                  <h2>Matching results</h2>
                  <p>{results.length} option{results.length === 1 ? '' : 's'} for {searched.vesselType === 'Any' ? 'any vessel' : searched.vesselType} in {searched.area}, {searched.durationDays} days from {searched.startDate}.</p>
                </div>
                <Link className="ch-btn ghost" to="/charter/request/new" state={{ criteria: searched }}>Refine as a full request</Link>
              </div>

              {results.length === 0 ? (
                <Empty icon="ri-ship-line" title="No vessel is available for these requirements">
                  Only approved vessels that are free for the whole period, large enough and operating in or next to your area are shown.
                  Try different dates, a smaller capacity or another area — or submit a request and our team will look into it.
                </Empty>
              ) : (
                <div className="ch-grid">
                  {results.map((m) => (
                    <MatchCard
                      key={m.vessel?.id}
                      match={m}
                      actions={
                        <button
                          type="button"
                          className="ch-btn primary"
                          disabled={busyVessel !== null}
                          onClick={() => void start(searched, m.vessel!.id)}
                        >
                          {busyVessel === m.vessel?.id ? 'Requesting…' : 'Request Quotation'}
                        </button>
                      }
                    />
                  ))}
                </div>
              )}
            </>
          )}
        </div>
      </section>

      <section className="ch-section" style={{ background: '#f5f7fa' }}>
        <div className="ch-wrap">
          <div className="ch-section-head"><div><h2>How it works</h2></div></div>
          <div className="ch-grid" style={{ gridTemplateColumns: 'repeat(auto-fit, minmax(210px, 1fr))' }}>
            {STEPS.map((s, i) => (
              <div className="ch-panel" key={s.title}>
                <p className="ch-eyebrow">Step {i + 1}</p>
                <h3><i className={s.icon} style={{ color: 'var(--main-theme-color)' }} /> {s.title}</h3>
                <p className="ch-muted">{s.text}</p>
              </div>
            ))}
          </div>
        </div>
      </section>

      <section className="ch-section">
        <div className="ch-wrap">
          <div className="ch-section-head">
            <div><h2>Vessels on the platform</h2><p>Approved vessels from registered companies.</p></div>
            <Link className="ch-btn ghost" to="/charter/vessels">Browse all vessels</Link>
          </div>
          {featured.loading && <Loading />}
          {featured.error && <ErrorBox message={featured.error} onRetry={() => void featured.reload()} />}
          {featured.data && (featured.data.items.length === 0
            ? <Empty title="No vessels yet">Vessel-owning companies can register and list their fleet.</Empty>
            : <div className="ch-grid">{featured.data.items.map((v) => <VesselCard key={v.id} vessel={v} />)}</div>)}
          <div className="ch-note" style={{ marginTop: 28 }}>
            Own supply boats or tugs? <Link to="/charter/signup?type=Company"><strong>Register your company</strong></Link> to list vessels and receive charter requests.
          </div>
        </div>
      </section>
    </>
  );
};

export default CharterHome;
