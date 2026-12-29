import { type FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { SearchCenter } from '../../api/types';
import { hasPointLocation, withCoordinates, withoutLocation, withParam, withPostcode } from './searchParams';

const radii = ['1', '2', '5', '10', '20'];

interface Props {
  params: URLSearchParams;
  onChange: (next: URLSearchParams) => void;
  center?: SearchCenter;
  postcodeError?: string;
}

export function LocationControls({ params, onChange, center, postcodeError }: Props) {
  const { t } = useTranslation();
  const [postcode, setPostcode] = useState(params.get('postcode') ?? '');
  const [localError, setLocalError] = useState<string | null>(null);
  const [locating, setLocating] = useState(false);

  const cityName = center?.source === 'city' ? (center.label ?? t('city.berlin')) : t('city.berlin');
  const pointBased = hasPointLocation(params);
  const label = !center
    ? null
    : center.source === 'city'
      ? t('location.city', { city: cityName })
      : center.source === 'postcode'
        ? t('location.postcode', { code: center.label })
        : t('location.coordinates');

  const submit = (event: FormEvent) => {
    event.preventDefault();
    const value = postcode.trim();
    if (!/^\d{5}$/.test(value)) {
      setLocalError(t('location.postcodeInvalid'));
      return;
    }
    setLocalError(null);
    onChange(withPostcode(params, value));
  };

  const locate = () => {
    if (!('geolocation' in navigator)) {
      setLocalError(t('location.geoDenied'));
      return;
    }
    setLocating(true);
    navigator.geolocation.getCurrentPosition(
      ({ coords }) => {
        setLocating(false);
        setLocalError(null);
        setPostcode('');
        onChange(withCoordinates(params, coords.latitude, coords.longitude));
      },
      () => {
        setLocating(false);
        setLocalError(t('location.geoDenied'));
      },
      { maximumAge: 300_000, timeout: 10_000 },
    );
  };

  const error = localError ?? postcodeError;

  return (
    <section aria-label={t('location.section')} className="rounded-2xl border border-line bg-white p-4">
      <div className="flex flex-col gap-3 lg:flex-row lg:items-end">
        <form onSubmit={submit} className="flex flex-1 gap-2" role="search">
          <div className="flex-1">
            <label htmlFor="location-postcode" className="mb-1 block text-xs font-semibold text-ink-soft">
              {t('location.label')}
            </label>
            <input
              id="location-postcode"
              inputMode="numeric"
              autoComplete="postal-code"
              maxLength={5}
              value={postcode}
              onChange={(e) => setPostcode(e.target.value)}
              placeholder={t('location.postcodePlaceholder')}
              aria-invalid={error ? true : undefined}
              aria-describedby={error ? 'location-error' : undefined}
              className="w-full rounded-full border border-line px-4 py-2"
            />
          </div>
          <button type="submit" className="self-end rounded-full bg-ink px-4 py-2 text-sm font-semibold text-white hover:bg-ink-soft">
            {t('location.apply')}
          </button>
        </form>

        <div className="flex flex-wrap items-end gap-2">
          <button
            type="button"
            onClick={locate}
            disabled={locating}
            className="rounded-full border border-line px-4 py-2 text-sm font-medium hover:border-ink disabled:opacity-60"
          >
            {locating ? t('location.locating') : t('location.useLocation')}
          </button>
          {pointBased && (
            <>
              <div>
                <label htmlFor="location-radius" className="mb-1 block text-xs font-semibold text-ink-soft">
                  {t('location.radius')}
                </label>
                <select
                  id="location-radius"
                  value={params.get('radiusKm') ?? '5'}
                  onChange={(e) => onChange(withParam(params, 'radiusKm', e.target.value))}
                  className="rounded-full border border-line bg-white px-3 py-2 text-sm"
                >
                  {radii.map((km) => (
                    <option key={km} value={km}>
                      {t('location.radiusValue', { km })}
                    </option>
                  ))}
                </select>
              </div>
              <button
                type="button"
                onClick={() => {
                  setPostcode('');
                  onChange(withoutLocation(params));
                }}
                className="rounded-full px-3 py-2 text-sm font-medium text-coral-dark hover:underline"
              >
                {t('location.wholeCity', { city: t('city.berlin') })}
              </button>
            </>
          )}
        </div>
      </div>
      {label && <p className="mt-3 text-sm text-ink-soft">{label}{center?.radiusKm ? ` · ${t('location.radiusValue', { km: center.radiusKm })}` : ''}</p>}
      {error && (
        <p id="location-error" role="alert" className="mt-2 text-sm font-medium text-coral-dark">
          {error}
        </p>
      )}
    </section>
  );
}
