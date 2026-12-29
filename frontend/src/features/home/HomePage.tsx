import { type FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate } from 'react-router';

const saleTypes = [
  { slug: 'seasonal', key: 'saleType.seasonal' },
  { slug: 'midSeason', key: 'saleType.midSeason' },
  { slug: 'clearance', key: 'saleType.clearance' },
  { slug: 'flash', key: 'saleType.flash' },
] as const;

export function HomePage() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const [query, setQuery] = useState('');

  const onSubmit = (event: FormEvent) => {
    event.preventDefault();
    const value = query.trim();
    const isPostcode = /^\d{5}$/.test(value);
    const params = new URLSearchParams({ city: 'berlin' });
    if (value) params.set(isPostcode ? 'postcode' : 'q', value);
    void navigate(`/sales?${params.toString()}`);
  };

  const onUseLocation = () => {
    if (!('geolocation' in navigator)) return;
    navigator.geolocation.getCurrentPosition(({ coords }) => {
      const params = new URLSearchParams({
        lat: coords.latitude.toFixed(5),
        lng: coords.longitude.toFixed(5),
        radiusKm: '5',
      });
      void navigate(`/sales?${params.toString()}`);
    });
  };

  return (
    <div className="flex flex-col gap-12">
      <section className="rounded-3xl bg-ink px-6 py-10 text-white sm:px-10 sm:py-16">
        <h1 className="max-w-2xl font-display text-3xl leading-tight font-semibold sm:text-5xl">
          {t('home.headline')}
        </h1>
        <p className="mt-4 max-w-xl text-white/80 sm:text-lg">{t('home.intro')}</p>

        <form onSubmit={onSubmit} className="mt-8 flex max-w-xl flex-col gap-3 sm:flex-row" role="search">
          <label htmlFor="home-search" className="sr-only">{t('home.searchLabel')}</label>
          <input
            id="home-search"
            type="search"
            inputMode="search"
            autoComplete="postal-code"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder={t('home.searchPlaceholder')}
            className="w-full rounded-full border-0 bg-white px-5 py-3 text-ink placeholder:text-ink-soft/70"
          />
          <button type="submit" className="rounded-full bg-coral px-6 py-3 font-semibold whitespace-nowrap hover:bg-coral-dark">
            {t('home.searchButton')}
          </button>
        </form>
        <button type="button" onClick={onUseLocation} className="mt-3 text-sm text-white/80 underline-offset-4 hover:underline">
          {t('home.useLocation')}
        </button>
      </section>

      <section aria-labelledby="sale-types">
        <h2 id="sale-types" className="mb-4 font-display text-xl font-semibold">{t('home.browseByType')}</h2>
        <ul className="grid grid-cols-2 gap-3 sm:grid-cols-4">
          {saleTypes.map((type) => (
            <li key={type.slug}>
              <Link
                to={`/sales?saleTypes=${type.slug}`}
                className="block rounded-2xl border border-line bg-white px-4 py-5 font-medium transition hover:-translate-y-0.5 hover:border-coral"
              >
                {t(type.key)}
              </Link>
            </li>
          ))}
        </ul>
      </section>
    </div>
  );
}
