import { useCallback, useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router';
import { signalrApi } from '../../api';
import { clientApi, getSession, listMyNotifications, markAllNotificationsRead, markNotificationRead } from '../../api/charter';
import { useAlert } from '../../context/AlertContext';
import { useCharterAuth } from '../../context/CharterAuthContext';
import type { NotificationRecord } from '../../api/types';

/** Where a charter notification leads, from the ids in its payload and which side the viewer is on. */
function targetFor(n: NotificationRecord, company: boolean, admin: boolean): string | null {
  try {
    const d = (JSON.parse(n.payload) as { data?: { requestId?: string; bookingId?: string; quotationId?: string; vesselId?: string; companyId?: string } }).data ?? {};
    if (admin) return `/admin/charter${d.bookingId ? '?tab=bookings' : d.quotationId ? '?tab=quotations' : d.requestId ? '?tab=requests' : d.vesselId ? '?tab=vessels' : ''}`;
    if (d.bookingId) return company ? `/charter/company/bookings/${d.bookingId}` : `/charter/bookings/${d.bookingId}`;
    const chat = n.notificationType === 'CharterChatMessage';
    if (!company) {
      if (!d.requestId) return null;
      return `/charter/requests/${d.requestId}${d.quotationId ? `?${chat ? 'chat' : 'quotation'}=${d.quotationId}` : ''}`;
    }
    if (d.quotationId) {
      if (chat) return `/charter/company?tab=quotations&chat=${d.quotationId}`;
      if (n.notificationType === 'CharterQuotationAccepted') return '/charter/company?tab=bookings';
      return `/charter/company?tab=quotations&quote=${d.quotationId}`;
    }
    if (d.requestId) return '/charter/company?tab=requests';
    if (d.vesselId) return `/charter/company/vessels/${d.vesselId}`;
    if (d.companyId) return '/charter/company?tab=profile';
    return '/charter/company';
  } catch {
    return null;
  }
}

/**
 * For an account that both charters and lists vessels: is this notification about its fleet?
 * The client endpoints only return the user's own requests and bookings, so "not found" means the owner side.
 */
async function isOwnerSide(n: NotificationRecord): Promise<boolean> {
  try {
    const d = (JSON.parse(n.payload) as { data?: { requestId?: string; bookingId?: string } }).data ?? {};
    if (d.bookingId) await clientApi.booking(d.bookingId);
    else if (d.requestId) await clientApi.request(d.requestId);
    else return true;
    return false;
  } catch {
    return true;
  }
}

/** Header bell: the signed-in user's notifications, kept live over the notifications hub. */
const NotificationBell: React.FC = () => {
  const { user, hasRole } = useCharterAuth();
  const alert = useAlert();
  const navigate = useNavigate();
  const [items, setItems] = useState<NotificationRecord[]>([]);
  const [open, setOpen] = useState(false);
  const box = useRef<HTMLDivElement>(null);

  const load = useCallback(() => {
    listMyNotifications().then((r) => { setItems(r.items); }).catch(() => { /* bell stays empty */ });
  }, []);

  useEffect(() => {
    if (!user || !getSession()) { setItems([]); return; }
    load();
    const hub = signalrApi.createNotificationsHubConnection(() => getSession()?.accessToken ?? '');
    // Admins are also in the hub's broadcast group, so only keep what is addressed to this user.
    signalrApi.onNotificationEvent(hub, (e) => {
      if (e.action !== 'create' || e.record.userId !== user.id) return;
      setItems((p) => [e.record, ...p].slice(0, 20));
      alert.info(e.record.message, e.record.title);
    });
    hub.onreconnected(() => { void signalrApi.joinUserNotifications(hub); });
    hub.start().then(() => signalrApi.joinUserNotifications(hub)).catch(() => { /* push is optional; the list still loads */ });
    return () => { void hub.stop(); };
    // eslint-disable-next-line react-hooks/exhaustive-deps -- alert is a stable context object
  }, [user, load]);

  useEffect(() => {
    const away = (e: MouseEvent) => { if (!box.current?.contains(e.target as Node)) setOpen(false); };
    document.addEventListener('mousedown', away);
    return () => { document.removeEventListener('mousedown', away); };
  }, []);

  if (!user) return null;
  const unread = items.filter((n) => n.status === 'Unread').length;

  const openOne = async (n: NotificationRecord) => {
    setOpen(false);
    if (n.status === 'Unread') {
      setItems((p) => p.map((x) => (x.id === n.id ? { ...x, status: 'Read' } : x)));
      void markNotificationRead(n.id);
    }
    const owner = hasRole('Company') && (!hasRole('Client') || await isOwnerSide(n));
    const to = targetFor(n, owner, hasRole('Superuser'));
    if (to) void navigate(to);
  };

  const readAll = () => {
    setItems((p) => p.map((x) => ({ ...x, status: 'Read' })));
    void markAllNotificationsRead();
  };

  return (
    <div className="ch-bell" ref={box}>
      <button type="button" className="ch-btn ghost sm" aria-label={`Notifications, ${String(unread)} unread`} aria-expanded={open}
        onClick={() => { setOpen(!open); }}>
        <i className="ri-notification-3-line" />
        {unread > 0 && <span className="ch-bell-count">{unread}</span>}
      </button>
      {open && (
        <div className="ch-bell-menu" role="menu">
          <div className="ch-bell-head">
            <strong>Notifications</strong>
            {unread > 0 && <button type="button" className="ch-link" onClick={readAll}>Mark all read</button>}
          </div>
          {items.length === 0 && <p className="ch-muted ch-bell-empty">You're all caught up.</p>}
          {items.map((n) => (
            <button type="button" key={n.id} role="menuitem" className={`ch-bell-item${n.status === 'Unread' ? ' unread' : ''}`}
              onClick={() => void openOne(n)}>
              <b>{n.title}</b>
              <span>{n.message}</span>
              <small>{new Date(n.createdAt + (n.createdAt.endsWith('Z') ? '' : 'Z')).toLocaleString()}</small>
            </button>
          ))}
        </div>
      )}
    </div>
  );
};

export default NotificationBell;
