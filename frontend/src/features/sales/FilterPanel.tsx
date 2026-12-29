import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { type FacetCount, type SaleFacets, saleTypes } from '../../api/types';
import { activeFilterCount, clearFilters, type MultiKey, toggleMulti, withParam } from './searchParams';

interface Props {
  params: URLSearchParams;
  facets?: SaleFacets;
  onChange: (next: URLSearchParams) => void;
}

const discounts = ['20', '30', '50', '70'];
const endsWithin = ['1', '3', '7', '14'];

function Group({ title, children }: { title: string; children: ReactNode }) {
  return (
    <fieldset className="border-t border-line pt-4 first:border-t-0 first:pt-0">
      <legend className="mb-2 text-sm font-semibold">{title}</legend>
      <div className="flex flex-col gap-1.5">{children}</div>
    </fieldset>
  );
}

function CheckOption({ label, count, checked, onToggle }: { label: string; count?: number; checked: boolean; onToggle: () => void }) {
  return (
    <label className="flex cursor-pointer items-center gap-2 text-sm">
      <input type="checkbox" checked={checked} onChange={onToggle} className="h-4 w-4 accent-coral" />
      <span className="flex-1">{label}</span>
      {count !== undefined && <span className="text-xs text-ink-soft">{count}</span>}
    </label>
  );
}

export function FilterPanel({ params, facets, onChange }: Props) {
  const { t } = useTranslation();
  const typeCounts = new Map(facets?.saleTypes.map((f) => [f.key, f.count]));

  const facetGroup = (key: MultiKey, title: string, values: FacetCount[] | undefined) => {
    const selected = params.getAll(key);
    if (!values?.length && selected.length === 0) return null;
    return (
      <Group title={title}>
        {(values ?? []).map((f) => (
          <CheckOption
            key={f.key}
            label={f.label}
            count={f.count}
            checked={selected.includes(f.key)}
            onToggle={() => onChange(toggleMulti(params, key, f.key))}
          />
        ))}
      </Group>
    );
  };

  return (
    <div className="flex flex-col gap-4 rounded-2xl border border-line bg-white p-4">
      <Group title={t('filters.saleTypes')}>
        {saleTypes.map((type) => (
          <CheckOption
            key={type}
            label={t(`saleType.${type}`)}
            count={typeCounts.get(type) ?? 0}
            checked={params.getAll('saleTypes').includes(type)}
            onToggle={() => onChange(toggleMulti(params, 'saleTypes', type))}
          />
        ))}
      </Group>

      <Group title={t('filters.channel')}>
        {(['', 'inStore', 'online'] as const).map((value) => (
          <label key={value || 'all'} className="flex cursor-pointer items-center gap-2 text-sm">
            <input
              type="radio"
              name="channel"
              checked={(params.get('channel') ?? '') === value}
              onChange={() => onChange(withParam(params, 'channel', value || null))}
              className="h-4 w-4 accent-coral"
            />
            {value ? t(`channel.${value}`) : t('filters.channelAll')}
          </label>
        ))}
        <label className="mt-1 flex cursor-pointer items-center gap-2 text-sm">
          <input
            type="checkbox"
            checked={params.get('includeOnline') !== 'false'}
            disabled={params.get('channel') !== null}
            onChange={(e) => onChange(withParam(params, 'includeOnline', e.target.checked ? null : 'false'))}
            className="h-4 w-4 accent-coral"
          />
          {t('filters.includeOnline')}
        </label>
      </Group>

      <Group title={t('filters.minDiscount')}>
        <select
          aria-label={t('filters.minDiscount')}
          value={params.get('minDiscount') ?? ''}
          onChange={(e) => onChange(withParam(params, 'minDiscount', e.target.value || null))}
          className="rounded-full border border-line bg-white px-3 py-2 text-sm"
        >
          <option value="">{t('filters.any')}</option>
          {discounts.map((d) => (
            <option key={d} value={d}>
              {t('filters.minDiscountValue', { value: d })}
            </option>
          ))}
        </select>
      </Group>

      <Group title={t('filters.endsWithin')}>
        <select
          aria-label={t('filters.endsWithin')}
          value={params.get('endsWithinDays') ?? ''}
          onChange={(e) => onChange(withParam(params, 'endsWithinDays', e.target.value || null))}
          className="rounded-full border border-line bg-white px-3 py-2 text-sm"
        >
          <option value="">{t('filters.any')}</option>
          {endsWithin.map((d) => (
            <option key={d} value={d}>
              {t('filters.endsWithinDays', { count: Number(d) })}
            </option>
          ))}
        </select>
      </Group>

      {facetGroup('categoryIds', t('filters.categories'), facets?.categories)}
      {facetGroup('retailerIds', t('filters.retailers'), facets?.retailers)}
      {facetGroup('brandIds', t('filters.brands'), facets?.brands)}

      {activeFilterCount(params) > 0 && (
        <button
          type="button"
          onClick={() => onChange(clearFilters(params))}
          className="self-start text-sm font-semibold text-coral-dark hover:underline"
        >
          {t('search.reset')}
        </button>
      )}
    </div>
  );
}
