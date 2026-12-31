import { useRef, useState } from 'react';
import { companyApi, imageUrl, openDocument } from '../../api/charter';
import type { CharterVessel, SaveVesselBody, SpecField } from '../../api/charter';
import { useAlert } from '../../context/AlertContext';
import { formatApiError } from '../../utils/formatApiError';
import { useCharterConfig } from './SearchPanel';
import { CountrySelect } from './CountryPhone';
import { Loading, Modal, day, todayIso, useLoad } from './ui';

interface Props { vessel: CharterVessel | null; onClose: () => void; onSaved: () => void }

const toForm = (v: CharterVessel | null) => ({
  name: v?.name ?? '', imoNumber: v?.imoNumber ?? '', mmsi: v?.mmsi ?? '', vesselType: v?.vesselType ?? 'Supply Boat',
  capacity: v?.capacity ? String(v.capacity) : '', operatingArea: v?.operatingArea ?? '',
  dailyRate: v?.dailyRate != null ? String(v.dailyRate) : '', mobilizationCost: v?.mobilizationCost ? String(v.mobilizationCost) : '',
  demobilizationCost: v?.demobilizationCost ? String(v.demobilizationCost) : '', status: v?.status ?? 'Available',
  flagCountry: v?.flagCountry ?? '', notes: v?.notes ?? '',
  currentPort: v?.currentPort ?? '', yearBuilt: v?.yearBuilt != null ? String(v.yearBuilt) : '',
  classSociety: toSociety(v?.classSociety ?? ''), crewCount: v?.crewCount != null ? String(v.crewCount) : '',
});

const CLASS_SOCIETIES = [
  'ABS (American Bureau of Shipping)', 'BV (Bureau Veritas)', 'CCS (China Classification Society)', 'CRS (Croatian Register of Shipping)', 'DNV',
  'IRS (Indian Register of Shipping)', 'KR (Korean Register)', "LR (Lloyd's Register)", 'NK (ClassNK)', 'PRS (Polish Register of Shipping)',
  'RINA', 'RS (Russian Maritime Register)', 'TL (Türk Loydu)', 'Other',
];
/** Short names typed before this was a list ("BV") select the matching entry; anything else stays as its own option. */
const toSociety = (v: string) => CLASS_SOCIETIES.find((s) => s.split(' (')[0].toLowerCase() === v.trim().toLowerCase()) ?? v;

type SpecValues = Record<string, string | number | boolean>;

/** Create/edit a vessel; once it exists, photos and availability windows can be managed too. */
const VesselFormModal: React.FC<Props> = ({ vessel, onClose, onSaved }) => {
  const alert = useAlert();
  const { config } = useCharterConfig();
  const [f, setF] = useState(toForm(vessel));
  const [current, setCurrent] = useState<CharterVessel | null>(vessel);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [win, setWin] = useState({ from: '', to: '' });
  const [specs, setSpecs] = useState<SpecValues>(vessel?.specs ?? {});
  const [doc, setDoc] = useState({ docType: '', expiresOn: '' });
  const docRef = useRef<HTMLInputElement>(null);
  const fields = config?.specFields[f.vesselType] ?? [];
  const fileRef = useRef<HTMLInputElement>(null);
  const windows = useLoad(() => (current ? companyApi.windows(current.id) : Promise.resolve([])), [current?.id]);
  const set = (k: keyof typeof f, v: string) => { setF((p) => ({ ...p, [k]: v })); };

  // Text saved before a field became a list may not be one of its options; the owner picks again.
  const known = (s: SpecField) => s.kind !== 'choice' || !!s.options?.includes(String(specs[s.key]));

  const save = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError(null);
    const body: SaveVesselBody = {
      name: f.name.trim(), imoNumber: f.imoNumber.trim(), mmsi: f.mmsi.trim(), vesselType: f.vesselType, capacity: Number(f.capacity),
      operatingArea: f.operatingArea, dailyRate: Number(f.dailyRate), mobilizationCost: Number(f.mobilizationCost || 0),
      demobilizationCost: Number(f.demobilizationCost || 0), status: f.status, flagCountry: f.flagCountry.trim(), notes: f.notes.trim(),
      currentPort: f.currentPort.trim() || undefined,
      yearBuilt: f.yearBuilt ? Number(f.yearBuilt) : undefined, // An untouched short name ("BV") is sent back as it was, so it doesn't count as an edit.
      classSociety: current && f.classSociety === toSociety(current.classSociety ?? '') ? current.classSociety ?? '' : f.classSociety,
      crewCount: f.crewCount ? Number(f.crewCount) : undefined,
      // Only this type's fields are sent; blank ones are left out.
      specs: Object.fromEntries(fields.filter((s) => specs[s.key] !== undefined && specs[s.key] !== '' && known(s)).map((s) => [s.key, specs[s.key]])),
    };
    try {
      if (current) {
        const v = await companyApi.updateVessel(current.id, body);
        setCurrent(v);
        alert.success(v.approvalStatus === 'Pending' ? 'Vessel updated. It will be listed once an administrator approves it.' : 'Vessel updated.');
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
      {vessel?.approvalStatus === 'Approved' && (
        <p className="ch-note" style={{ marginBottom: 14 }}>Changes to the details or photos are reviewed again: the vessel is hidden until an administrator approves them. Status and current location can be changed freely.</p>
      )}
      <form id="vessel-form" className="ch-form-grid" onSubmit={(e) => void save(e)}>
        <label className="ch-field full"><span>Vessel name *</span><input className="ch-input" required maxLength={200} value={f.name} onChange={(e) => { set('name', e.target.value); }} /></label>
        <label className="ch-field"><span>Type *</span>
          <select className="ch-input" value={f.vesselType} onChange={(e) => { set('vesselType', e.target.value); }}>
            {(config?.vesselTypes ?? [f.vesselType]).map((t) => <option key={t}>{t}</option>)}
          </select></label>
        <label className="ch-field"><span>IMO number</span><input className="ch-input" inputMode="numeric" minLength={7} maxLength={7} pattern="[0-9]{7}" title="7 digits" placeholder="7 digits, e.g. 9123456" value={f.imoNumber} onChange={(e) => { set('imoNumber', e.target.value.replace(/\D/g, '')); }} /></label>
        <label className="ch-field"><span>MMSI *</span><input className="ch-input" required inputMode="numeric" minLength={9} maxLength={9} pattern="[0-9]{9}" title="9 digits" placeholder="9 digits, e.g. 622123456" value={f.mmsi} onChange={(e) => { set('mmsi', e.target.value.replace(/\D/g, '')); }} />
          <small>Required. Lets clients open this vessel&apos;s live position on MyShipTracking and VesselFinder.</small></label>
        <label className="ch-field"><span>Capacity / tonnage (t) (optional)</span><input className="ch-input" type="number" min={0} step="any" value={f.capacity} onChange={(e) => { set('capacity', e.target.value); }} /></label>
        <label className="ch-field"><span>Operating area *</span>
          <select className="ch-input" required value={f.operatingArea} onChange={(e) => { set('operatingArea', e.target.value); }}>
            <option value="">Select…</option>{config?.areas.map((a) => <option key={a.name}>{a.name}</option>)}
          </select></label>
        <label className="ch-field"><span>Daily rental rate ({config?.currency}) *</span><input className="ch-input" type="number" required min={0.01} step="0.01" value={f.dailyRate} onChange={(e) => { set('dailyRate', e.target.value); }} /></label>
        <label className="ch-field"><span>Status</span>
          <select className="ch-input" value={f.status} onChange={(e) => { set('status', e.target.value); }}>
            <option value="Available">Available</option><option value="Busy">Busy</option><option value="UnderMaintenance">Under maintenance</option><option value="Inactive">Inactive</option>
          </select></label>
        <label className="ch-field"><span>Mobilization cost ({config?.currency})</span><input className="ch-input" type="number" min={0} step="0.01" placeholder="0" value={f.mobilizationCost} onChange={(e) => { set('mobilizationCost', e.target.value); }} /></label>
        <label className="ch-field"><span>Demobilization cost ({config?.currency})</span><input className="ch-input" type="number" min={0} step="0.01" placeholder="0" value={f.demobilizationCost} onChange={(e) => { set('demobilizationCost', e.target.value); }} /></label>
        <CountrySelect label="Flag" value={f.flagCountry} onChange={(iso) => { set('flagCountry', iso); }} />
        <label className="ch-field"><span>Current location</span>
          <select className="ch-input" value={f.currentPort} onChange={(e) => { set('currentPort', e.target.value); }}>
            {!f.currentPort && <option value="">Select…</option>}
            {f.currentPort && !config?.areas.some((a) => a.name === f.currentPort) && <option>{f.currentPort}</option>}
            {config?.areas.map((a) => <option key={a.name}>{a.name}</option>)}
          </select></label>
        <label className="ch-field"><span>Year built</span><input className="ch-input" type="number" min={1900} max={new Date().getFullYear() + 1} value={f.yearBuilt} onChange={(e) => { set('yearBuilt', e.target.value); }} /></label>
        <label className="ch-field"><span>Classification society</span>
          <select className="ch-input" value={f.classSociety} onChange={(e) => { set('classSociety', e.target.value); }}>
            <option value="">Not specified</option>
            {f.classSociety && !CLASS_SOCIETIES.includes(f.classSociety) && <option>{f.classSociety}</option>}
            {CLASS_SOCIETIES.map((s) => <option key={s}>{s}</option>)}
          </select></label>
        <label className="ch-field"><span>Number of crew</span><input className="ch-input" type="number" min={0} value={f.crewCount} onChange={(e) => { set('crewCount', e.target.value); }} /></label>

        {fields.length > 0 && <h4 className="full" style={{ fontSize: '1rem', margin: '10px 0 0' }}>{f.vesselType}: technical specifications</h4>}
        {fields.map((s) => (
          <label className="ch-field" key={s.key}>
            <span>{s.label}{s.unit ? ` (${s.unit})` : ''}</span>
            {s.kind === 'bool' ? (
              <select className="ch-input" value={specs[s.key] === undefined ? '' : String(specs[s.key])}
                onChange={(e) => { setSpecs((p) => { const n = { ...p }; if (e.target.value === '') delete n[s.key]; else n[s.key] = e.target.value === 'true'; return n; }); }}>
                <option value="">Not specified</option><option value="true">Yes</option><option value="false">No</option>
              </select>
            ) : s.kind === 'choice' ? (
              <select className="ch-input" value={known(s) ? String(specs[s.key]) : ''} onChange={(e) => { setSpecs((p) => ({ ...p, [s.key]: e.target.value })); }}>
                <option value="">Not specified</option>{s.options?.map((o) => <option key={o}>{o}</option>)}
              </select>
            ) : (
              <input className="ch-input" type={s.kind === 'number' ? 'number' : 'text'} min={s.kind === 'number' ? 0 : undefined} step="any"
                value={String(specs[s.key] ?? '')}
                onChange={(e) => { setSpecs((p) => ({ ...p, [s.key]: s.kind === 'number' && e.target.value !== '' ? Number(e.target.value) : e.target.value })); }} />
            )}
          </label>
        ))}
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

          <h4 style={{ fontSize: '1rem', margin: '22px 0 8px' }}>Certificates &amp; insurance (PDF)</h4>
          <p className="ch-muted" style={{ marginBottom: 10 }}>Class certificate, P&amp;I and H&amp;M insurance, ISM, ISPS and safety certificates. Each needs an expiry date; you are reminded a month before it expires.</p>
          {current.documents.map((d) => (
            <div key={d.id} style={{ display: 'flex', alignItems: 'center', gap: 10, marginBottom: 6, flexWrap: 'wrap' }}>
              <strong>{d.docType}</strong><span>expires {day(d.expiresOn)}</span>
              {d.expired ? <span className="ch-badge red">Expired</span> : d.expiringSoon ? <span className="ch-badge amber">Expires soon</span> : null}
              <button type="button" className="ch-link" onClick={() => void guard(() => openDocument(current.id, d.id))}>Open</button>
              <button type="button" className="ch-link" onClick={() => void guard(async () => { await companyApi.removeDocument(current.id, d.id); setCurrent(await companyApi.vessel(current.id)); }, 'Document removed.')}>Remove</button>
            </div>
          ))}
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'end', marginTop: 8 }}>
            <label className="ch-field"><span>Document</span>
              <select className="ch-input" value={doc.docType} onChange={(e) => { setDoc({ ...doc, docType: e.target.value }); }}>
                <option value="">Select…</option>{config?.documentTypes.map((t) => <option key={t}>{t}</option>)}
              </select></label>
            <label className="ch-field"><span>Expiry date</span><input className="ch-input" type="date" value={doc.expiresOn} onChange={(e) => { setDoc({ ...doc, expiresOn: e.target.value }); }} /></label>
            <input ref={docRef} type="file" accept="application/pdf,.pdf" hidden onChange={(e) => {
              const file = e.target.files?.[0];
              if (file) void guard(async () => { setCurrent(await companyApi.addDocument(current.id, file, doc.docType, doc.expiresOn)); setDoc({ docType: '', expiresOn: '' }); }, 'Document uploaded.');
              if (docRef.current) docRef.current.value = '';
            }} />
            <button type="button" className="ch-btn ghost sm" disabled={!doc.docType || !doc.expiresOn} onClick={() => docRef.current?.click()}><i className="ri-upload-2-line" /> Upload PDF</button>
          </div>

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
