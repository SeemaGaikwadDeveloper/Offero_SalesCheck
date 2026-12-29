import { type FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router';
import { isAdmin, useMe } from '../../api/auth';
import { type AdminStore, adminApi, type StoreInput, useAdminMutation, useAdminRetailers, useAdminStores } from '../../api/admin';
import { LazyStoreMap } from '../../components/map/LazyStoreMap';
import { SampleBadge } from '../../components/ui/SampleBadge';
import { EmptyState, LoadingState } from '../../components/ui/States';
import { formatAddress } from '../../lib/format';
import { buttonDanger, buttonPrimary, buttonSecondary, Field, fieldErrors, inputClass, Panel, problemMessage, toNull } from './ui';

export function StoresAdminPage() {
  const { t } = useTranslation();
  const [params, setParams] = useSearchParams();
  const retailerId = params.get('retailerId') ?? '';
  const retailers = useAdminRetailers();
  const stores = useAdminStores(retailerId || undefined);
  const [editing, setEditing] = useState<AdminStore | 'new' | null>(null);

  return (
    <div className="flex flex-col gap-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="font-display text-3xl font-semibold">{t('admin.nav.stores')}</h1>
        <button type="button" className={buttonPrimary} onClick={() => setEditing('new')}>+ {t('admin.stores.new')}</button>
      </div>

      <label htmlFor="stores-retailer" className="sr-only">{t('admin.sales.retailer')}</label>
      <select id="stores-retailer" value={retailerId} className={`${inputClass} sm:w-72`}
        onChange={(e) => setParams(e.target.value ? { retailerId: e.target.value } : {})}>
        <option value="">{t('admin.stores.allRetailers')}</option>
        {retailers.data?.map((r) => <option key={r.id} value={r.id}>{r.name}</option>)}
      </select>

      {editing && (
        <StoreForm key={editing === 'new' ? 'new' : editing.id} store={editing === 'new' ? undefined : editing}
          defaultRetailerId={retailerId} onDone={() => setEditing(null)} />
      )}

      {stores.isPending ? (
        <LoadingState />
      ) : !stores.data?.length ? (
        <EmptyState title={t('stores.none')} />
      ) : (
        <ul className="divide-y divide-line rounded-2xl border border-line bg-white">
          {stores.data.map((s) => (
            <li key={s.id} className="flex flex-wrap items-center justify-between gap-3 px-4 py-3">
              <div>
                <p className="flex items-center gap-2 font-medium">
                  {s.name} {s.status !== 'active' && <span className="text-xs text-ink-soft">({t(`admin.stores.status.${s.status}`)})</span>}
                  {s.isSample && <SampleBadge />}
                </p>
                <p className="text-xs text-ink-soft">{s.retailerName} · {formatAddress(s)}</p>
              </div>
              <button type="button" className={buttonSecondary} onClick={() => setEditing(s)}>{t('admin.edit')}</button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

function StoreForm({ store, defaultRetailerId, onDone }: { store?: AdminStore; defaultRetailerId: string; onDone: () => void }) {
  const { t } = useTranslation();
  const { data: me } = useMe();
  const retailers = useAdminRetailers();
  const [input, setInput] = useState<StoreInput>({
    retailerId: store?.retailerId ?? defaultRetailerId, name: store?.name ?? '', street: store?.street ?? '',
    houseNumber: store?.houseNumber ?? null, postcode: store?.postcode ?? '', citySlug: store?.citySlug ?? 'berlin',
    lat: store?.lat ?? null, lng: store?.lng ?? null, phone: store?.phone ?? null, status: store?.status ?? 'active',
  });
  const save = useAdminMutation(adminApi.saveStore);
  const remove = useAdminMutation(adminApi.deleteStore);
  const geocode = useAdminMutation(adminApi.geocode);
  const errors = fieldErrors(save.error);
  const set = <K extends keyof StoreInput>(key: K, value: StoreInput[K]) => setInput((i) => ({ ...i, [key]: value }));

  const submit = (event: FormEvent) => {
    event.preventDefault();
    save.mutate({ id: store?.id, input }, { onSuccess: onDone });
  };

  const locate = () =>
    geocode.mutate(
      { street: input.street, houseNumber: input.houseNumber, postcode: input.postcode, city: 'Berlin' },
      { onSuccess: (r) => setInput((i) => ({ ...i, lat: Number(r.lat.toFixed(6)), lng: Number(r.lng.toFixed(6)) })) },
    );

  const coordinate = (value: string) => (value.trim() === '' ? null : Number(value.replace(',', '.')));

  return (
    <Panel title={store ? t('admin.stores.edit', { name: store.name }) : t('admin.stores.new')}>
      <form onSubmit={submit} className="grid gap-4 sm:grid-cols-2" noValidate>
        <Field id="store-retailer" label={t('admin.sales.retailer')} error={errors.retailerid}>
          <select id="store-retailer" required value={input.retailerId} onChange={(e) => set('retailerId', e.target.value)} className={inputClass}>
            <option value="">{t('admin.choose')}</option>
            {retailers.data?.map((r) => <option key={r.id} value={r.id}>{r.name}</option>)}
          </select>
        </Field>
        <Field id="store-name" label={t('admin.fields.name')} error={errors.name}>
          <input id="store-name" required value={input.name} onChange={(e) => set('name', e.target.value)} className={inputClass} />
        </Field>
        <Field id="store-street" label={t('admin.stores.street')} error={errors.street}>
          <input id="store-street" required value={input.street} onChange={(e) => set('street', e.target.value)} className={inputClass} />
        </Field>
        <div className="grid grid-cols-2 gap-4">
          <Field id="store-number" label={t('admin.stores.houseNumber')} error={errors.housenumber}>
            <input id="store-number" value={input.houseNumber ?? ''} onChange={(e) => set('houseNumber', toNull(e.target.value))} className={inputClass} />
          </Field>
          <Field id="store-postcode" label={t('location.label')} error={errors.postcode}>
            <input id="store-postcode" required inputMode="numeric" maxLength={5} value={input.postcode} onChange={(e) => set('postcode', e.target.value)} className={inputClass} />
          </Field>
        </div>
        <div className="grid grid-cols-2 gap-4">
          <Field id="store-lat" label={t('admin.stores.lat')} error={errors.lat}>
            <input id="store-lat" inputMode="decimal" value={input.lat ?? ''} onChange={(e) => set('lat', coordinate(e.target.value))} className={inputClass} />
          </Field>
          <Field id="store-lng" label={t('admin.stores.lng')} error={errors.lng}>
            <input id="store-lng" inputMode="decimal" value={input.lng ?? ''} onChange={(e) => set('lng', coordinate(e.target.value))} className={inputClass} />
          </Field>
        </div>
        <div className="flex flex-col justify-end gap-1">
          <button type="button" className={buttonSecondary} disabled={geocode.isPending || !input.street || !/^\d{5}$/.test(input.postcode)} onClick={locate}>
            {geocode.isPending ? t('location.locating') : t('admin.stores.geocode')}
          </button>
          <p className="text-xs text-ink-soft">
            {geocode.isError ? t('admin.stores.geocodeFailed') : t('admin.stores.geocodeHint')}
          </p>
        </div>
        <Field id="store-phone" label={t('admin.stores.phone')} error={errors.phone}>
          <input id="store-phone" type="tel" value={input.phone ?? ''} onChange={(e) => set('phone', toNull(e.target.value))} className={inputClass} />
        </Field>
        <Field id="store-status" label={t('admin.sales.status')}>
          <select id="store-status" value={input.status} onChange={(e) => set('status', e.target.value as StoreInput['status'])} className={inputClass}>
            {(['active', 'closed', 'hidden'] as const).map((s) => <option key={s} value={s}>{t(`admin.stores.status.${s}`)}</option>)}
          </select>
        </Field>
        {input.lat != null && input.lng != null && !Number.isNaN(input.lat) && !Number.isNaN(input.lng) && (
          <div className="sm:col-span-2">
            <LazyStoreMap className="h-56" points={[{ id: 'preview', lat: input.lat, lng: input.lng, title: input.name || t('admin.stores.preview') }]} />
          </div>
        )}
        <div className="flex flex-wrap items-center gap-2 sm:col-span-2">
          <button type="submit" className={buttonPrimary} disabled={save.isPending}>{t('admin.save')}</button>
          <button type="button" className={buttonSecondary} onClick={onDone}>{t('admin.cancel')}</button>
          {store && isAdmin(me) && (
            <button type="button" className={buttonDanger} disabled={remove.isPending} onClick={() => remove.mutate(store.id, { onSuccess: onDone })}>{t('admin.delete')}</button>
          )}
          {save.error && Object.keys(errors).length === 0 && <p role="alert" className="text-sm text-coral-dark">{problemMessage(save.error, t('common.error'))}</p>}
        </div>
      </form>
    </Panel>
  );
}
