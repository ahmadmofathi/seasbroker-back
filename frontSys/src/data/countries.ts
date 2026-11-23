/**
 * Every country offered at registration: [ISO 3166-1 alpha-2, dial code, min and max national digits].
 * The ISO code is what gets stored, so "Egypt", "EGYPT" and "Egy" can never end up as three different values.
 * Names and flags are derived from the code (Intl + regional-indicator emoji), so there is no name table to keep in sync.
 */
const RAW: [string, string, number, number][] = [
  ['EG', '20', 10, 10], ['SA', '966', 9, 9], ['AE', '971', 9, 9], ['KW', '965', 8, 8], ['QA', '974', 8, 8], ['BH', '973', 8, 8],
  ['OM', '968', 8, 8], ['JO', '962', 9, 9], ['LB', '961', 7, 8], ['IQ', '964', 10, 10], ['SY', '963', 9, 9], ['YE', '967', 9, 9],
  ['LY', '218', 9, 9], ['TN', '216', 8, 8], ['DZ', '213', 9, 9], ['MA', '212', 9, 9], ['SD', '249', 9, 9], ['SO', '252', 8, 9],
  ['DJ', '253', 8, 8], ['ER', '291', 7, 7], ['TR', '90', 10, 10], ['GR', '30', 10, 10], ['CY', '357', 8, 8], ['MT', '356', 8, 8],
  ['IT', '39', 9, 11], ['ES', '34', 9, 9], ['FR', '33', 9, 9], ['DE', '49', 10, 11], ['GB', '44', 10, 10], ['IE', '353', 9, 9],
  ['NL', '31', 9, 9], ['BE', '32', 8, 9], ['NO', '47', 8, 8], ['DK', '45', 8, 8], ['SE', '46', 9, 9], ['FI', '358', 9, 10],
  ['PT', '351', 9, 9], ['PL', '48', 9, 9], ['RO', '40', 9, 9], ['BG', '359', 8, 9], ['HR', '385', 8, 9], ['UA', '380', 9, 9],
  ['RU', '7', 10, 10], ['CH', '41', 9, 9], ['AT', '43', 10, 11], ['US', '1', 10, 10], ['CA', '1', 10, 10], ['MX', '52', 10, 10],
  ['BR', '55', 10, 11], ['AR', '54', 10, 10], ['CL', '56', 9, 9], ['CO', '57', 10, 10], ['VE', '58', 10, 10], ['IN', '91', 10, 10],
  ['PK', '92', 10, 10], ['BD', '880', 10, 10], ['LK', '94', 9, 9], ['CN', '86', 11, 11], ['HK', '852', 8, 8], ['JP', '81', 10, 10],
  ['KR', '82', 9, 10], ['SG', '65', 8, 8], ['MY', '60', 9, 10], ['ID', '62', 9, 12], ['TH', '66', 9, 9], ['VN', '84', 9, 10],
  ['PH', '63', 10, 10], ['AU', '61', 9, 9], ['NZ', '64', 8, 10], ['ZA', '27', 9, 9], ['NG', '234', 10, 10], ['GH', '233', 9, 9],
  ['KE', '254', 9, 9], ['TZ', '255', 9, 9], ['AO', '244', 9, 9], ['MZ', '258', 9, 9], ['SN', '221', 9, 9], ['CI', '225', 10, 10],
  ['CM', '237', 9, 9], ['ET', '251', 9, 9], ['IR', '98', 10, 10], ['IL', '972', 9, 9], ['PS', '970', 9, 9], ['AZ', '994', 9, 9],
  ['KZ', '7', 10, 10], ['GE', '995', 9, 9], ['TT', '1', 10, 10], ['PA', '507', 7, 8], ['PE', '51', 9, 9],
  // Remaining countries: dial code known, national length accepted anywhere in 6–12 digits.
  ['AF', '93', 6, 12], ['AL', '355', 6, 12], ['AD', '376', 6, 12], ['AG', '1', 6, 12], ['AM', '374', 6, 12], ['AW', '297', 6, 12],
  ['BS', '1', 6, 12], ['BB', '1', 6, 12], ['BY', '375', 6, 12], ['BZ', '501', 6, 12], ['BJ', '229', 6, 12], ['BT', '975', 6, 12],
  ['BO', '591', 6, 12], ['BA', '387', 6, 12], ['BW', '267', 6, 12], ['BN', '673', 6, 12], ['BF', '226', 6, 12], ['BI', '257', 6, 12],
  ['KH', '855', 6, 12], ['CV', '238', 6, 12], ['CF', '236', 6, 12], ['TD', '235', 6, 12], ['KM', '269', 6, 12], ['CG', '242', 6, 12],
  ['CD', '243', 6, 12], ['CR', '506', 6, 12], ['CU', '53', 6, 12], ['CZ', '420', 6, 12], ['DM', '1', 6, 12], ['DO', '1', 6, 12],
  ['EC', '593', 6, 12], ['SV', '503', 6, 12], ['GQ', '240', 6, 12], ['EE', '372', 6, 12], ['SZ', '268', 6, 12], ['FJ', '679', 6, 12],
  ['GA', '241', 6, 12], ['GM', '220', 6, 12], ['GD', '1', 6, 12], ['GT', '502', 6, 12], ['GN', '224', 6, 12], ['GW', '245', 6, 12],
  ['GY', '592', 6, 12], ['HT', '509', 6, 12], ['HN', '504', 6, 12], ['HU', '36', 6, 12], ['IS', '354', 6, 12], ['JM', '1', 6, 12],
  ['KG', '996', 6, 12], ['LA', '856', 6, 12], ['LV', '371', 6, 12], ['LS', '266', 6, 12], ['LR', '231', 6, 12], ['LI', '423', 6, 12],
  ['LT', '370', 6, 12], ['LU', '352', 6, 12], ['MG', '261', 6, 12], ['MW', '265', 6, 12], ['MV', '960', 6, 12], ['ML', '223', 6, 12],
  ['MH', '692', 6, 12], ['MR', '222', 6, 12], ['MU', '230', 6, 12], ['MD', '373', 6, 12], ['MC', '377', 6, 12], ['MN', '976', 6, 12],
  ['ME', '382', 6, 12], ['MM', '95', 6, 12], ['NA', '264', 6, 12], ['NP', '977', 6, 12], ['NI', '505', 6, 12], ['NE', '227', 6, 12],
  ['MK', '389', 6, 12], ['PG', '675', 6, 12], ['PY', '595', 6, 12], ['RW', '250', 6, 12], ['KN', '1', 6, 12], ['LC', '1', 6, 12],
  ['VC', '1', 6, 12], ['WS', '685', 6, 12], ['SM', '378', 6, 12], ['ST', '239', 6, 12], ['RS', '381', 6, 12], ['SC', '248', 6, 12],
  ['SL', '232', 6, 12], ['SK', '421', 6, 12], ['SI', '386', 6, 12], ['SB', '677', 6, 12], ['SS', '211', 6, 12], ['SR', '597', 6, 12],
  ['TJ', '992', 6, 12], ['TL', '670', 6, 12], ['TG', '228', 6, 12], ['TO', '676', 6, 12], ['TM', '993', 6, 12], ['UG', '256', 6, 12],
  ['UY', '598', 6, 12], ['UZ', '998', 6, 12], ['VU', '678', 6, 12], ['ZM', '260', 6, 12], ['ZW', '263', 6, 12], ['KP', '850', 6, 12],
  ['TW', '886', 6, 12], ['XK', '383', 6, 12], ['PR', '1', 6, 12], ['GL', '299', 6, 12], ['NC', '687', 6, 12], ['PF', '689', 6, 12],
  ['RE', '262', 6, 12], ['MO', '853', 6, 12], ['BM', '1', 6, 12], ['KY', '1', 6, 12], ['GI', '350', 6, 12], ['GU', '1', 6, 12],
  ['CW', '599', 6, 12], ['FO', '298', 6, 12], ['VA', '379', 6, 12], ['AS', '1', 6, 12], ['AI', '1', 6, 12], ['VG', '1', 6, 12],
];

export interface Country { iso: string; dial: string; name: string; flag: string; min: number; max: number }

const names = typeof Intl !== 'undefined' && 'DisplayNames' in Intl ? new Intl.DisplayNames(['en'], { type: 'region' }) : null;
export const flagOf = (iso: string): string => String.fromCodePoint(0x1f1a5 + iso.charCodeAt(0), 0x1f1a5 + iso.charCodeAt(1));

export const COUNTRIES: Country[] = RAW
  .map(([iso, dial, min, max]) => ({ iso, dial, min, max, name: names?.of(iso) ?? iso, flag: flagOf(iso) }))
  .sort((a, b) => a.name.localeCompare(b.name));

export const countryByIso = (iso?: string | null): Country | undefined =>
  iso ? COUNTRIES.find((c) => c.iso === iso.toUpperCase()) : undefined;

/** Name for display; falls back to the stored text for older free-typed values. */
export const countryName = (value?: string | null): string => countryByIso(value)?.name ?? value ?? '—';

/** Country matches when the typed text starts the name or the ISO code (so "eg" finds Egypt and "un" finds United …). */
export const searchCountries = (q: string): Country[] => {
  const s = q.trim().toLowerCase();
  if (!s) return COUNTRIES;
  return COUNTRIES.filter((c) => c.name.toLowerCase().startsWith(s) || c.iso.toLowerCase() === s || c.name.toLowerCase().includes(` ${s}`));
};

/** Validates the national part (digits only, no leading 0 for the trunk prefix) against the country's length range. */
export function validatePhone(country: Country | undefined, national: string): string | null {
  if (!country) return 'Pick a country first.';
  const digits = national.replace(/\D/g, '').replace(/^0+/, '');
  if (digits.length === 0) return 'Enter your phone number.';
  if (digits.length < country.min || digits.length > country.max) {
    return country.min === country.max
      ? `A ${country.name} number has ${country.min} digits after +${country.dial}.`
      : `A ${country.name} number has ${country.min}–${country.max} digits after +${country.dial}.`;
  }
  return null;
}

export const toE164 = (country: Country, national: string): string => `+${country.dial}${national.replace(/\D/g, '').replace(/^0+/, '')}`;
