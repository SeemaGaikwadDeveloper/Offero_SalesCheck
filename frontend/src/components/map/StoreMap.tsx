import 'leaflet/dist/leaflet.css';
import { useEffect } from 'react';
import { CircleMarker, MapContainer, Popup, TileLayer, useMap } from 'react-leaflet';
import { Link } from 'react-router';

export interface MapPoint {
  id: string;
  lat: number;
  lng: number;
  title: string;
  subtitle?: string;
  href?: string;
}

interface Props {
  points: MapPoint[];
  center?: { lat: number; lng: number };
  className?: string;
}

function FitToPoints({ points, center }: Pick<Props, 'points' | 'center'>) {
  const map = useMap();
  useEffect(() => {
    const coords: [number, number][] = points.map((p) => [p.lat, p.lng]);
    if (center) coords.push([center.lat, center.lng]);
    if (coords.length === 1 && coords[0]) map.setView(coords[0], 15);
    else if (coords.length > 1) map.fitBounds(coords, { padding: [32, 32], maxZoom: 15 });
  }, [map, points, center]);
  return null;
}

/**
 * Store map with OpenStreetMap tiles. The public OSM tile server is fine for development;
 * production needs a tile provider whose usage policy allows the traffic.
 */
export default function StoreMap({ points, center, className = 'h-72' }: Props) {
  const start = center ?? points[0] ?? { lat: 52.520008, lng: 13.404954 };

  return (
    <div className={`overflow-hidden rounded-2xl border border-line ${className}`}>
      <MapContainer center={[start.lat, start.lng]} zoom={13} scrollWheelZoom={false} className="h-full w-full">
        <TileLayer
          attribution='&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>-Mitwirkende'
          url="https://tile.openstreetmap.org/{z}/{x}/{y}.png"
        />
        {center && (
          <CircleMarker center={[center.lat, center.lng]} radius={6} pathOptions={{ color: '#1f1b3a', fillOpacity: 1 }} />
        )}
        {points.map((p) => (
          <CircleMarker
            key={p.id}
            center={[p.lat, p.lng]}
            radius={9}
            pathOptions={{ color: '#d9432e', fillColor: '#ff5c45', fillOpacity: 0.9, weight: 2 }}
          >
            <Popup>
              <strong>{p.href ? <Link to={p.href}>{p.title}</Link> : p.title}</strong>
              {p.subtitle && <div>{p.subtitle}</div>}
            </Popup>
          </CircleMarker>
        ))}
        <FitToPoints points={points} center={center} />
      </MapContainer>
    </div>
  );
}
