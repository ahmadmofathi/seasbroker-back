import { useEffect, useRef } from 'react';
import L from 'leaflet';
import 'leaflet/dist/leaflet.css';
import ports from '../../utils/ports.json';

interface Props { center?: [number, number]; zoom?: number }

const EGYPT: [number, number] = [27, 34];

/** World ports on an OpenStreetMap base (no API key). Hover or tap a port for its name. */
const Map: React.FC<Props> = ({ center = EGYPT, zoom = 4 }) => {
  const box = useRef<HTMLDivElement>(null);
  const [lat, lng] = center;

  useEffect(() => {
    if (!box.current) return;
    // Page scrolling must not get trapped by the map: zoom with the buttons, double click or pinch.
    const map = L.map(box.current, { center: [lat, lng], zoom, minZoom: 2, scrollWheelZoom: false, preferCanvas: true, worldCopyJump: true });
    L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 18,
      attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors',
    }).addTo(map);

    for (const port of Object.values(ports)) {
      // Source data stores coordinates as [lng, lat]; a few ports have none.
      const c = 'coordinates' in port ? port.coordinates : null;
      if (c?.length !== 2) continue;
      const name = document.createElement('span');
      name.textContent = `⚓ ${port.name}${port.country ? `, ${port.country}` : ''}`;
      L.circleMarker([c[1], c[0]], { radius: 6, color: '#fff', weight: 1.5, fillColor: '#d90000', fillOpacity: 0.9 })
        .bindTooltip(name).bindPopup(name).addTo(map);
    }
    return () => { map.remove(); };
  }, [lat, lng, zoom]);

  // isolation keeps Leaflet's own z-indexes below the site header.
  return <div ref={box} role="region" aria-label="Map of ports" style={{ height: '50vh', width: '100%', isolation: 'isolate' }} />;
};

export default Map;
