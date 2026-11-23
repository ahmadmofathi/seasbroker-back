import { useCallback, useEffect, useRef, useState } from 'react';
import type { CharterMessage } from '../../api/charter';
import { formatApiError } from '../../utils/formatApiError';
import { dateTime } from './ui';

interface Props {
  load: () => Promise<CharterMessage[]>;
  send: (body: string) => Promise<CharterMessage>;
  /** Conversation is read-only (e.g. the quotation was withdrawn). */
  closed?: boolean;
}

/** Negotiation chat for one quotation, shared by the client and the owner. Polls so replies appear without a refresh. */
const ChatPanel: React.FC<Props> = ({ load, send, closed }) => {
  const [messages, setMessages] = useState<CharterMessage[]>([]);
  const [text, setText] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const log = useRef<HTMLDivElement>(null);

  const refresh = useCallback(async () => {
    try { setMessages(await load()); setError(null); } catch (e) { setError(formatApiError(e)); }
  }, [load]);

  useEffect(() => {
    void refresh();
    const t = setInterval(() => { void refresh(); }, 10000);
    return () => { clearInterval(t); };
  }, [refresh]);

  useEffect(() => { log.current?.scrollTo({ top: log.current.scrollHeight }); }, [messages.length]);

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    const body = text.trim();
    if (!body) return;
    setBusy(true);
    try { const m = await send(body); setMessages((p) => [...p, m]); setText(''); setError(null); } catch (err) { setError(formatApiError(err)); } finally { setBusy(false); }
  };

  return (
    <div className="ch-chat">
      <div className="ch-chat-log" ref={log} aria-live="polite">
        {messages.length === 0 && <p className="ch-muted" style={{ margin: 'auto' }}>No messages yet. Ask a question or negotiate here — the conversation stays on the platform.</p>}
        {messages.map((m) => (
          <div key={m.id} className={`ch-msg${m.mine ? ' mine' : ''}`}>
            {!m.mine && <strong>{m.senderName}</strong>}
            {m.body}
            <small>{dateTime(m.created)}</small>
          </div>
        ))}
      </div>
      {error && <div className="ch-alert" role="alert" style={{ margin: '0 10px 10px' }}>{error}</div>}
      {!closed && (
        <form onSubmit={(e) => void submit(e)}>
          <input className="ch-input" maxLength={2000} placeholder="Write a message…" value={text} onChange={(e) => { setText(e.target.value); }} aria-label="Message" />
          <button type="submit" className="ch-btn primary sm" disabled={busy || !text.trim()}>Send</button>
        </form>
      )}
    </div>
  );
};

export default ChatPanel;
