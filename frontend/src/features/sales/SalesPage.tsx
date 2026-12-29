import { type FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router';
import { useSaleSearch } from '../../api/catalogue';
import { ApiError } from '../../api/client';
import { type SaleSort, saleSorts } from '../../api/types';
import { EmptyState, ErrorState, LoadingState } from '../../components/ui/States';
import { FilterPanel } from './FilterPanel';
import { LocationControls } from './LocationControls';
import { SaleCard } from './SaleCard';
import { activeFilterCount, hasPointLocation, withParam } from './searchParams';

export function SalesPage() {
  const { t } = useTranslation();
  const [params, setParams] = useSearchParams();
  const [filtersOpen, setFiltersOpen] = useState(false);
  const [q, setQ] = useState(params.get('q') ?? '');
  const search = useSaleSearch(params);

  const onChange = (next: URLSearchParams) => setParams(next);
  const result = search.data;
  const postcodeError =
    search.error instanceof ApiError && search.error.fieldError('postcode') ? t('location.postcodeUnknown') : undefined;
  const sort = (params.get('sort') as SaleSort | null) ?? 'endingSoon';
  const pages = result ? Math.max(1, Math.ceil(result.total / result.pageSize)) : 1;
  const filterCount = activeFilterCount(params);

  const submitQuery = (event: FormEvent) => {
    event.preventDefault();
    onChange(withParam(params, 'q', q.trim() || null));
  };

  return (
    <div className="flex flex-col gap-5">
      <header className="flex flex-col gap-1">
        <h1 className="font-display text-3xl font-semibold">{t('search.title', { city: t('city.berlin') })}</h1>
        <p className="text-ink-soft">{t('search.subtitle')}</p>
      </header>

      <LocationControls
        key={params.get('postcode') ?? 'none'}
        params={params}
        onChange={onChange}
        center={result?.center}
        postcodeError={postcodeError}
      />

      <div className="grid gap-5 lg:grid-cols-[280px_1fr]">
        <aside aria-label={t('search.filters')}>
          <button
            type="button"
            onClick={() => setFiltersOpen((open) => !open)}
            aria-expanded={filtersOpen}
            aria-controls="sale-filters"
            className="mb-3 w-full rounded-full border border-line bg-white px-4 py-2 text-sm font-semibold lg:hidden"
          >
            {filtersOpen ? t('search.hideFilters') : t('search.showFilters', { count: filterCount })}
          </button>
          <div id="sale-filters" className={`${filtersOpen ? 'block' : 'hidden'} lg:block`}>
            <FilterPanel params={params} facets={result?.facets} onChange={onChange} />
          </div>
        </aside>

        <section aria-labelledby="results-heading" className="flex min-w-0 flex-col gap-4">
          <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
            <form onSubmit={submitQuery} className="flex flex-1 gap-2" role="search">
              <label htmlFor="sale-q" className="sr-only">{t('search.qLabel')}</label>
              <input
                id="sale-q"
                type="search"
                value={q}
                onChange={(e) => setQ(e.target.value)}
                placeholder={t('search.qPlaceholder')}
                className="w-full rounded-full border border-line bg-white px-4 py-2"
              />
            </form>
            <div className="flex items-center gap-2">
              <label htmlFor="sale-sort" className="text-sm text-ink-soft">{t('search.sortLabel')}</label>
              <select
                id="sale-sort"
                value={sort}
                onChange={(e) => onChange(withParam(params, 'sort', e.target.value === 'endingSoon' ? null : e.target.value))}
                className="rounded-full border border-line bg-white px-3 py-2 text-sm"
              >
                {saleSorts
                  .filter((s) => s !== 'distance' || hasPointLocation(params))
                  .map((s) => (
                    <option key={s} value={s}>
                      {t(`search.sort.${s}`)}
                    </option>
                  ))}
              </select>
            </div>
          </div>

          <h2 id="results-heading" className="text-sm font-semibold text-ink-soft" aria-live="polite">
            {result ? t('search.results', { count: result.total }) : ' '}
          </h2>

          {search.isPending ? (
            <LoadingState />
          ) : search.isError && !postcodeError ? (
            <ErrorState onRetry={() => void search.refetch()} />
          ) : !result || result.items.length === 0 ? (
            <EmptyState title={t('search.noResults')} hint={t('search.noResultsHint')} />
          ) : (
            <>
              <ul className={`grid gap-3 sm:grid-cols-2 xl:grid-cols-3 ${search.isPlaceholderData ? 'opacity-60' : ''}`}>
                {result.items.map((sale) => (
                  <li key={sale.id} className="flex">
                    <div className="flex w-full flex-col [&>article]:flex-1">
                      <SaleCard sale={sale} center={result.center} />
                    </div>
                  </li>
                ))}
              </ul>
              {pages > 1 && (
                <nav aria-label={t('search.pagination')} className="flex items-center justify-center gap-3 pt-2 text-sm">
                  <button
                    type="button"
                    disabled={result.page <= 1}
                    onClick={() => onChange(withParam(params, 'page', String(result.page - 1)))}
                    className="rounded-full border border-line bg-white px-4 py-2 disabled:opacity-40"
                  >
                    {t('search.prev')}
                  </button>
                  <span>{t('search.page', { page: result.page, pages })}</span>
                  <button
                    type="button"
                    disabled={result.page >= pages}
                    onClick={() => onChange(withParam(params, 'page', String(result.page + 1)))}
                    className="rounded-full border border-line bg-white px-4 py-2 disabled:opacity-40"
                  >
                    {t('search.next')}
                  </button>
                </nav>
              )}
            </>
          )}
        </section>
      </div>
    </div>
  );
}
