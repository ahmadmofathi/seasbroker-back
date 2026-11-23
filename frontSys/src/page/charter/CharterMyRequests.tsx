import { useState } from 'react';
import { Link } from 'react-router';
import { clientApi } from '../../api/charter';
import { Empty, ErrorBox, Loading, Pager, StatusBadge, day, money, useLoad } from '../../component/Charter/ui';

const CharterMyRequests: React.FC = () => {
  const [tab, setTab] = useState<'requests' | 'bookings'>('requests');
  const [page, setPage] = useState(1);
  const [status, setStatus] = useState('');

  const requests = useLoad(() => clientApi.requests(page, status || undefined), [page, status]);
  const bookings = useLoad(() => clientApi.bookings(page), [page]);

  const switchTab = (t: typeof tab) => { setTab(t); setPage(1); };

  return (
    <section className="ch-section">
      <div className="ch-wrap">
        <div className="ch-section-head">
          <div><p className="ch-eyebrow">Client area</p><h2>My requests</h2><p>Track every charter request, quotation and booking.</p></div>
          <Link to="/charter/request/new" className="ch-btn primary"><i className="ri-add-line" /> New request</Link>
        </div>

        <div className="ch-tabs" role="tablist">
          <button role="tab" aria-selected={tab === 'requests'} className={tab === 'requests' ? 'active' : ''} onClick={() => { switchTab('requests'); }}>Requests</button>
          <button role="tab" aria-selected={tab === 'bookings'} className={tab === 'bookings' ? 'active' : ''} onClick={() => { switchTab('bookings'); }}>Bookings</button>
        </div>

        {tab === 'requests' && (
          <>
            <div style={{ marginBottom: 14, maxWidth: 240 }}>
              <select className="ch-input" aria-label="Filter by status" value={status} onChange={(e) => { setStatus(e.target.value); setPage(1); }}>
                <option value="">All statuses</option>
                {['Draft', 'UnderReview', 'Matched', 'QuotationRequested', 'QuotationSent', 'Accepted', 'Rejected', 'Cancelled', 'Completed'].map((s) => <option key={s} value={s}>{s.replace(/([a-z])([A-Z])/g, '$1 $2')}</option>)}
              </select>
            </div>
            {requests.loading && <Loading />}
            {requests.error && <ErrorBox message={requests.error} onRetry={() => void requests.reload()} />}
            {requests.data && (requests.data.items.length === 0
              ? <Empty icon="ri-file-list-3-line" title="No requests yet">Describe the vessel you need and we will find matches.</Empty>
              : <>
                  <div className="ch-table-wrap">
                    <table className="ch-table">
                      <thead><tr><th>Reference</th><th>Area</th><th>Type</th><th>Capacity</th><th>Period</th><th>Quotes</th><th>Status</th><th /></tr></thead>
                      <tbody>
                        {requests.data.items.map((r) => (
                          <tr key={r.id}>
                            <td><strong>{r.referenceNumber}</strong></td>
                            <td>{r.area}</td>
                            <td>{r.vesselType}</td>
                            <td>{r.requiredCapacity.toLocaleString()} t</td>
                            <td>{day(r.startDate)} · {r.durationDays}d</td>
                            <td>{r.quotationCount}</td>
                            <td><StatusBadge status={r.status} /></td>
                            <td><Link className="ch-btn ghost sm" to={`/charter/requests/${r.id}`}>Open</Link></td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                  <Pager page={requests.data.page} totalPages={requests.data.totalPages} onPage={setPage} />
                </>)}
          </>
        )}

        {tab === 'bookings' && (
          <>
            {bookings.loading && <Loading />}
            {bookings.error && <ErrorBox message={bookings.error} onRetry={() => void bookings.reload()} />}
            {bookings.data && (bookings.data.items.length === 0
              ? <Empty icon="ri-ship-line" title="No bookings yet">Accept a quotation to create a booking.</Empty>
              : <>
                  <div className="ch-table-wrap">
                    <table className="ch-table">
                      <thead><tr><th>Booking</th><th>Vessel</th><th>Company</th><th>Dates</th><th>Total</th><th>Status</th><th /></tr></thead>
                      <tbody>
                        {bookings.data.items.map((b) => (
                          <tr key={b.id}>
                            <td><strong>{b.referenceNumber}</strong></td>
                            <td>{b.vessel?.name}</td>
                            <td>{b.companyName}</td>
                            <td>{day(b.startDate)} → {day(b.endDate)}</td>
                            <td>{money(b.estimatedTotalCost, b.currency)}</td>
                            <td><StatusBadge status={b.status} /></td>
                            <td><Link className="ch-btn ghost sm" to={`/charter/bookings/${b.id}`}>Open</Link></td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                  <Pager page={bookings.data.page} totalPages={bookings.data.totalPages} onPage={setPage} />
                </>)}
          </>
        )}
      </div>
    </section>
  );
};

export default CharterMyRequests;
