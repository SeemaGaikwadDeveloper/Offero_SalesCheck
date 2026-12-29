import { type FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { isAdmin, useMe } from '../../api/auth';
import { type AdminRetailer, adminApi, type RetailerInput, useAdminBrands, useAdminMutation, useAdminRetailers } from '../../api/admin';
import { SampleBadge } from '../../components/ui/SampleBadge';
import { EmptyState, LoadingState } from '../../components/ui/States';
import { buttonDanger, buttonPrimary, buttonSecondary, Field, fieldErrors, inputClass, Panel, problemMessage, toNull } from './ui';

const slugify = (name: string) =>
  name.toLowerCase().normalize('NFKD').replace(/[\u0300-\u036f]/g, '').replace(/ß/g, 'ss')
    .replace(/[^a-z0-9]+/g, '-').replace(/^-+|-+$/g, '').slice(0, 80);

const toInput = (r?: AdminRetailer): RetailerInput => ({
  name: r?.name ?? '', slug: r?.slug ?? '', websiteUrl: r?.websiteUrl ?? null, logoUrl: r?.logoUrl ?? null,
  description: r?.description ?? null, shipsToDe: r?.shipsToDe ?? true, status: r?.status ?? 'active',
  brandIds: r?.brands.map((b) => b.id) ?? [],
});

export function RetailersAdminPage() {
  const { t } = useTranslation();
  const retailers = useAdminRetailers();
  const [editing, setEditing] = useState<AdminRetailer | 'new' | null>(null);

  return (
    <div className="flex flex-col gap-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="font-display text-3xl font-semibold">{t('admin.nav.retailers')}</h1>
        <button type="button" className={buttonPrimary} onClick={() => setEditing('new')}>+ {t('admin.retailers.new')}</button>
      </div>

      {editing && (
        <RetailerForm key={editing === 'new' ? 'new' : editing.id} retailer={editing === 'new' ? undefined : editing} onDone={() => setEditing(null)} />
      )}

      {retailers.isPending ? (
        <LoadingState />
      ) : !retailers.data?.length ? (
        <EmptyState title={t('admin.retailers.none')} />
      ) : (
        <ul className="divide-y divide-line rounded-2xl border border-line bg-white">
          {retailers.data.map((r) => (
            <li key={r.id} className="flex flex-wrap items-center justify-between gap-3 px-4 py-3">
              <div>
                <p className="flex items-center gap-2 font-medium">
                  {r.name} {r.status === 'hidden' && <span className="text-xs text-ink-soft">({t('admin.retailers.hidden')})</span>}
                  {r.isSample && <SampleBadge />}
                </p>
                <p className="text-xs text-ink-soft">/{r.slug} · {t('admin.retailers.counts', { stores: r.storeCount, sales: r.saleCount })}</p>
              </div>
              <button type="button" className={buttonSecondary} onClick={() => setEditing(r)}>{t('admin.edit')}</button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

function RetailerForm({ retailer, onDone }: { retailer?: AdminRetailer; onDone: () => void }) {
  const { t } = useTranslation();
  const { data: me } = useMe();
  const brands = useAdminBrands();
  const [input, setInput] = useState<RetailerInput>(() => toInput(retailer));
  const [slugTouched, setSlugTouched] = useState(!!retailer);
  const save = useAdminMutation(adminApi.saveRetailer);
  const remove = useAdminMutation(adminApi.deleteRetailer);
  const errors = fieldErrors(save.error);

  const submit = (event: FormEvent) => {
    event.preventDefault();
    save.mutate({ id: retailer?.id, input }, { onSuccess: onDone });
  };

  return (
    <Panel title={retailer ? t('admin.retailers.edit', { name: retailer.name }) : t('admin.retailers.new')}>
      <form onSubmit={submit} className="grid gap-4 sm:grid-cols-2" noValidate>
        <Field id="retailer-name" label={t('admin.fields.name')} error={errors.name}>
          <input id="retailer-name" required value={input.name} className={inputClass}
            onChange={(e) => setInput((i) => ({ ...i, name: e.target.value, slug: slugTouched ? i.slug : slugify(e.target.value) }))} />
        </Field>
        <Field id="retailer-slug" label={t('admin.fields.slug')} error={errors.slug} hint={t('admin.fields.slugHint')}>
          <input id="retailer-slug" required value={input.slug} className={inputClass}
            onChange={(e) => { setSlugTouched(true); setInput((i) => ({ ...i, slug: e.target.value })); }} />
        </Field>
        <Field id="retailer-website" label={t('admin.fields.website')} error={errors.websiteurl}>
          <input id="retailer-website" type="url" value={input.websiteUrl ?? ''} className={inputClass}
            onChange={(e) => setInput((i) => ({ ...i, websiteUrl: toNull(e.target.value) }))} />
        </Field>
        <Field id="retailer-logo" label={t('admin.fields.logo')} error={errors.logourl}>
          <input id="retailer-logo" type="url" value={input.logoUrl ?? ''} className={inputClass}
            onChange={(e) => setInput((i) => ({ ...i, logoUrl: toNull(e.target.value) }))} />
        </Field>
        <div className="sm:col-span-2">
          <Field id="retailer-description" label={t('admin.sales.description')} error={errors.description}>
            <textarea id="retailer-description" rows={2} value={input.description ?? ''} className={inputClass}
              onChange={(e) => setInput((i) => ({ ...i, description: toNull(e.target.value) }))} />
          </Field>
        </div>
        <Field id="retailer-status" label={t('admin.sales.status')}>
          <select id="retailer-status" value={input.status} className={inputClass}
            onChange={(e) => setInput((i) => ({ ...i, status: e.target.value as RetailerInput['status'] }))}>
            <option value="active">{t('admin.retailers.active')}</option>
            <option value="hidden">{t('admin.retailers.hidden')}</option>
          </select>
        </Field>
        <label className="flex items-center gap-2 self-end pb-2 text-sm">
          <input type="checkbox" checked={input.shipsToDe} onChange={(e) => setInput((i) => ({ ...i, shipsToDe: e.target.checked }))} className="h-4 w-4 accent-coral" />
          {t('retailer.shipsToDe')}
        </label>
        <fieldset className="flex max-h-48 flex-col gap-1.5 overflow-y-auto sm:col-span-2">
          <legend className="mb-1 text-xs font-semibold text-ink-soft">{t('filters.brands')}</legend>
          {brands.data?.map((b) => (
            <label key={b.id} className="flex items-center gap-2 text-sm">
              <input type="checkbox" checked={input.brandIds.includes(b.id)} className="h-4 w-4 accent-coral"
                onChange={() => setInput((i) => ({ ...i, brandIds: i.brandIds.includes(b.id) ? i.brandIds.filter((x) => x !== b.id) : [...i.brandIds, b.id] }))} />
              {b.name}
            </label>
          ))}
        </fieldset>
        <div className="flex flex-wrap items-center gap-2 sm:col-span-2">
          <button type="submit" className={buttonPrimary} disabled={save.isPending}>{t('admin.save')}</button>
          <button type="button" className={buttonSecondary} onClick={onDone}>{t('admin.cancel')}</button>
          {retailer && isAdmin(me) && (
            <button type="button" className={buttonDanger} disabled={remove.isPending} onClick={() => remove.mutate(retailer.id, { onSuccess: onDone })}>
              {t('admin.delete')}
            </button>
          )}
          {save.error && Object.keys(errors).length === 0 && <p role="alert" className="text-sm text-coral-dark">{problemMessage(save.error, t('common.error'))}</p>}
          {remove.error && <p role="alert" className="text-sm text-coral-dark">{problemMessage(remove.error, t('common.error'))}</p>}
        </div>
      </form>
    </Panel>
  );
}

export { slugify };
