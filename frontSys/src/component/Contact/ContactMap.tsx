import Map from '../Common/Map';

const ALEXANDRIA: [number, number] = [31.2001, 29.9187];

const ContactMap: React.FC = () => <Map center={ALEXANDRIA} zoom={10} />;

export default ContactMap;
