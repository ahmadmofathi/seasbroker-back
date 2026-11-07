import { useRef, useState } from 'react';
import { companyApi, imageUrl } from '../../api/charter';
import type { CharterVessel, SaveVesselBody } from '../../api/charter';
import { useAlert } from '../../context/AlertContext';
import { formatApiError } from '../../utils/formatApiError';
import { useCharterConfig } from './SearchPanel';
import { Loading, Modal, day, todayIso, useLoad } from './ui';

interface Props { vessel: CharterVessel | null; onClose: () => void; onSaved: () => void }

const toForm = (v: CharterVessel | null) => ({
  name: v?.name ?? '', imoNumber: v?.imoNumber ?? '', vesselType: v?.vesselType ?? 'Supply Boat',
  capacity: v ? String(v.capacity) : '', operatingArea: v?.operatingArea ?? '',
  dailyRate: v?.dailyRate != null ? String(v.dailyRate) : '', mobilizationCost: String(v?.mobilizationCost ?? 0),
  demobilizationCost: String(v?.demobilizationCost ?? 0), status: v?.status ?? 'Available',
  flagCountry: v?.flagCountry ?? '', notes: v?.notes ?? '',
});

/** Create/edit a vessel; once it exists, photos and availability windows can be managed too. */
const VesselFormModal: React.FC<Props> = ({ vessel, onClose, onSaved }) => {
  const alert = useAlert();
  const { config } = useCharterConfig();
  const [f, setF] = useState(toForm(vessel));
  const [current, setCurrent] = useState<CharterVessel | null>(vessel);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [win, setWin] = useState({ from: '', to: '' });
  const fileRef = useRef<HTMLInputElement>(null);
  const windows = useLoad(() => (current ? companyApi.windows(current.id) : Promise.resolve([])), [current?.id]);
  const set = (k: keyof typeof f, v: string) => { setF((p) => ({ ...p, [k]: v })); };

  const save = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError(null);
    const body: SaveVesselBody = {
      name: f.name.trim(), imoNumber: f.imoNumber.trim(), vesselType: f.vesselType, capacity: Number(f.capacity),
      operatingArea: f.operatingArea, dailyRate: Number(f.dailyRate), mobilizationCost: Number(f.mobilizationCost || 0),
      demobilizationCost: Number(f.demobilizationCost || 0), status: f.status, flagCountry: f.flagCountry.trim(), notes: f.notes.trim(),
    };
    try {
      if (current) {
        const v = await companyApi.updateVessel(current.id, body);
        setCurrent(v);
        alert.success('Vessel updated.');
        onSaved();
      } else {
        const v = await companyApi.createVessel(body);
        setCurrent(v);
        alert.success('Vessel registered. It will be listed once an administrator approves it. You can now add photos.');
        onSaved();
      }
    } catch (err) {
      setError(formatApiError(err));
    } finally {
      setBusy(false);
    }
  };

  const guard = async (fn: () => Promise<unknown>, ok?: string) => {
    try { await fn(); if (ok) alert.success(ok); onSaved(); } catch (err) { alert.error(formatApiError(err)); }
  };

  const upload = (files: FileList | null) => {
    const file = files?.[0];
    if (!file || !current) return;
    void guard(async () => { setCurrent(await companyApi.addImage(current.id, file)); }, 'Photo added.');
    if (fileRef.current) fileRef.current.value = '';
  };

  return (
    <Modal
      title={vessel || current ? `Edit ${current?.name ?? vessel?.name}` : 'Register a vessel'}
      onClose={onClose}
      footer={<>
        <button type="button" className="ch-btn ghost" onClick={onClose}>Close</button>
        <button type="submit" form="vessel-form" className="ch-btn primary" disabled={busy}>{busy ? 'Saving…' : current ? 'Save changes' : 'Register vessel'}</button>
      </>}
    >
      <form id="vessel-form" className="ch-form-grid" onSubmit={(e) => void save(e)}>
        <label className="ch-field full"><span>Vessel name *</span><input className="ch-input" required maxLength={200} value={f.name} onChange={(e) => { set('name', e.target.value); }} /></label>
        <label className="ch-field"><span>Type *</span>
          <select className="ch-input" value={f.vesselType} onChange={(e) => { set('vesselType', e.target.value); }}><option>Supply Boat</option><option>Tugboat</option></select></label>
        <label className="ch-field"><span>IMO number</span><input className="ch-input" inputMode="numeric" maxLength={7} value={f.imoNumber} onChange={(e) => { set('imoNumber', e.target.value.replace(/\D/g, '')); }} /></label>
        <label className="ch-field"><span>Capacity / tonnage (t) *</span><input className="ch-input" type="number" required min={1} step="any" value={f.capacity} onChange={(e) => { set('capacity', e.target.value); }} /></label>
        <label className="ch-field"><span>Operating area *</span>
          <select className="ch-input" required value={f.operatingArea} onChange={(e) => { set('operatingArea', e.target.value); }}>
            <option value="">Select…</option>{config?.areas.map((a) => <option key={a.name}>{a.name}</option>)}
          </select></label>
        <label className="ch-field"><span>Daily rental rate ({config?.currency}) *</span><input className="ch-input" type="number" required min={0.01} step="0.01" value={f.dailyRate} onChange={(e) => { set('dailyRate', e.target.value); }} /></label>
        <label className="ch-field"><span>Status</span>
          <select className="ch-input" value={f.status} onChange={(e) => { set('status', e.target.value); }}>
            <option value="Available">Available</option><option value="Busy">Busy</option><option value="UnderMaintenance">Under maintenance</option><option value="Inactive">Inactive</option>
          </select></label>
        <label className="ch-field"><span>Mobilization cost ({config?.currency})</span><input className="ch-input" type="number" min={0} step="0.01" value={f.mobilizationCost} onChange={(e) => { set('mobilizationCost', e.target.value); }} /></label>
        <label className="ch-field"><span>Demobilization cost ({config?.currency})</span><input className="ch-input" type="number" min={0} step="0.01" value={f.demobilizationCost} onChange={(e) => { set('demobilizationCost', e.target.value); }} /></label>
        <label className="ch-field"><span>Flag</span><input className="ch-input" value={f.flagCountry} onChange={(e) => { set('flagCountry', e.target.value); }} /></label>
        <label className="ch-field full"><span>Description</span><textarea className="ch-input" maxLength={2000} value={f.notes} onChange={(e) => { set('notes', e.target.value); }} /></label>
        {error && <div className="ch-alert full" role="alert"><i className="ri-error-warning-line" /> {error}</div>}
      </form>

      <hr style={{ margin: '22px 0', borderColor: 'var(--ch-line)' }} />
      {!current ? (
        <p className="ch-muted">Save the vessel first, then add photos and availability windows.</p>
      ) : (
        <>
          <h4 style={{ fontSize: '1rem', marginBottom: 8 }}>Photos ({current.imageUrls.length}/8)</h4>
          <div className="ch-gallery" style={{ gridTemplateColumns: 'repeat(auto-fill, minmax(96px, 1fr))' }}>
            {current.imageUrls.map((u) => {
              const imageId = u.split('/').pop()!;
              return (
                <div key={u} style={{ position: 'relative' }}>
                  <img src={imageUrl(u)} alt="" />
                  <button type="button" className="ch-icon-btn" aria-label="Remove photo"
                    style={{ position: 'absolute', top: 2, right: 2, background: '#fff', borderRadius: '50%', width: 24, height: 24, fontSize: '1rem' }}
                    onClick={() => void guard(async () => { setCurrent(await companyApi.removeImage(current.id, imageId).then(async () => (await companyApi.vessels()).items.find((x) => x.id === current.id) ?? current)); }, 'Photo removed.')}>
                    <i className="ri-close-line" />
                  </button>
                </div>
              );
            })}
          </div>
          <input ref={fileRef} type="file" accept="image/jpeg,image/png,image/webp" hidden onChange={(e) => { upload(e.target.files); }} />
          <button type="button" className="ch-btn ghost sm" style={{ marginTop: 10 }} disabled={current.imageUrls.length >= 8} onClick={() => fileRef.current?.click()}>
            <i className="ri-image-add-line" /> Add photo
          </button>
          <p className="ch-muted" style={{ marginTop: 6 }}>JPEG, PNG or WebP, up to 5 MB each.</p>

          <h4 style={{ fontSize: '1rem', margin: '22px 0 8px' }}>Availability windows</h4>
          <p className="ch-muted" style={{ marginBottom: 10 }}>Optional. With no windows the vessel is open-ended and only blocked by bookings. When you add windows, a charter must fit entirely inside one.</p>
          {windows.loading ? <Loading /> : (windows.data ?? []).map((w) => (
            <div key={w.id} style={{ display: 'flex', alignItems: 'center', gap: 10, marginBottom: 6 }}>
              <span>{day(w.from)} → {day(w.to)}</span>
              <button type="button" className="ch-link" onClick={() => void guard(async () => { await companyApi.removeWindow(current.id, w.id); await windows.reload(); })}>Remove</button>
            </div>
          ))}
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'end', marginTop: 8 }}>
            <label className="ch-field"><span>From</span><input className="ch-input" type="date" min={todayIso()} value={win.from} onChange={(e) => { setWin({ ...win, from: e.target.value }); }} /></label>
            <label className="ch-field"><span>To</span><input className="ch-input" type="date" min={win.from || todayIso()} value={win.to} onChange={(e) => { setWin({ ...win, to: e.target.value }); }} /></label>
            <button type="button" className="ch-btn ghost sm" disabled={!win.from || !win.to}
              onClick={() => void guard(async () => { await companyApi.addWindow(current.id, win.from, win.to); setWin({ from: '', to: '' }); await windows.reload(); }, 'Window added.')}>Add window</button>
          </div>
        </>
      )}
    </Modal>
  );
};

export default VesselFormModal;
