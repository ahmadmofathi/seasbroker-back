import { useEffect, useId, useRef, useState } from 'react';
import { countryByIso, searchCountries, validatePhone } from '../../data/countries';
import type { Country } from '../../data/countries';

/** Searchable country list: type the first letters, pick from the matches. The value is the ISO code. */
export const CountrySelect: React.FC<{ value: string; onChange: (iso: string) => void; label?: string; required?: boolean }> = ({
  value, onChange, label = 'Country', required,
}) => {
  const id = useId();
  const selected = countryByIso(value);
  const [text, setText] = useState(selected ? `${selected.flag} ${selected.name}` : '');
  const [open, setOpen] = useState(false);
  const box = useRef<HTMLDivElement>(null);
  const matches = searchCountries(selected && text === `${selected.flag} ${selected.name}` ? '' : text).slice(0, 8);

  useEffect(() => {
    const off = (e: MouseEvent) => { if (!box.current?.contains(e.target as Node)) setOpen(false); };
    document.addEventListener('mousedown', off);
    return () => { document.removeEventListener('mousedown', off); };
  }, []);

  const pick = (c: Country) => { onChange(c.iso); setText(`${c.flag} ${c.name}`); setOpen(false); };

  return (
    <div className="ch-field ch-combo" ref={box}>
      <span>{label}{required ? ' *' : ''}</span>
      <input
        className="ch-input" role="combobox" aria-expanded={open} aria-controls={id} autoComplete="off" placeholder="Start typing, e.g. Eg…"
        required={required && !value}
        value={text}
        onFocus={() => { setOpen(true); }}
        onChange={(e) => { setText(e.target.value); onChange(''); setOpen(true); }}
        onKeyDown={(e) => { if (e.key === 'Enter' && open && matches[0]) { e.preventDefault(); pick(matches[0]); } }}
      />
      {open && (
        <ul id={id} role="listbox" className="ch-combo-list">
          {matches.length === 0 ? <li className="none">No country matches</li> : matches.map((c) => (
            <li key={c.iso} role="option" aria-selected={c.iso === value} onMouseDown={(e) => { e.preventDefault(); pick(c); }}>
              <span>{c.flag}</span> {c.name} <small>+{c.dial}</small>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
};

/** Phone number tied to the chosen country: shows the flag and +code, and checks the digit count. */
export const PhoneField: React.FC<{ country: string; value: string; onChange: (national: string) => void; label?: string }> = ({
  country, value, onChange, label = 'Phone',
}) => {
  const c = countryByIso(country);
  const [touched, setTouched] = useState(false);
  const problem = touched ? validatePhone(c, value) : null;

  return (
    <label className="ch-field">
      <span>{label} *</span>
      <div className="ch-phone">
        <span className="ch-phone-code" aria-hidden>{c ? `${c.flag} +${c.dial}` : '🌐 +'}</span>
        <input
          className="ch-input" type="tel" inputMode="numeric" autoComplete="tel-national" required disabled={!c}
          placeholder={c ? 'Phone number' : 'Choose a country first'}
          value={value}
          onChange={(e) => { onChange(e.target.value.replace(/[^\d\s-]/g, '')); }}
          onBlur={() => { setTouched(true); }}
        />
      </div>
      {problem && <small className="ch-error">{problem}</small>}
    </label>
  );
};
