import { type FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { isAdmin, useMe } from '../../api/auth';
import { type AdminBrand, adminApi, type BrandInput, useAdminBrands, useAdminMutation } from '../../api/admin';
import { SampleBadge } from '../../components/ui/SampleBadge';
import { EmptyState, LoadingState } from '../../components/ui/States';
import { slugify } from './RetailersAdminPage';
import { buttonDanger, buttonPrimary, buttonSecondary, Field, fieldErrors, inputClass, Panel, problemMessage, toNull } from './ui';

export function BrandsAdminPage() {
  const { t } = useTranslation();
  const brands = useAdminBrands();
  const [editing, setEditing] = useState<AdminBrand | 'new' | null>(null);

  return (
    <div className="flex flex-col gap-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="font-display text-3xl font-semibold">{t('admin.nav.brands')}</h1>
        <button type="button" className={buttonPrimary} onClick={() => setEditing('new')}>+ {t('admin.brands.new')}</button>
      </div>
      {editing && <BrandForm key={editing === 'new' ? 'new' : editing.id} brand={editing === 'new' ? undefined : editing} onDone={() => setEditing(null)} />}
      {brands.isPending ? (
        <LoadingState />
      ) : !brands.data?.length ? (
        <EmptyState title={t('admin.brands.none')} />
      ) : (
        <ul className="divide-y divide-line rounded-2xl border border-line bg-white">
          {brands.data.map((b) => (
            <li key={b.id} className="flex items-center justify-between gap-3 px-4 py-3">
              <p className="flex items-center gap-2 font-medium">{b.name} <span className="text-xs text-ink-soft">/{b.slug}</span>{b.isSample && <SampleBadge />}</p>
              <button type="button" className={buttonSecondary} onClick={() => setEditing(b)}>{t('admin.edit')}</button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

function BrandForm({ brand, onDone }: { brand?: AdminBrand; onDone: () => void }) {
  const { t } = useTranslation();
  const { data: me } = useMe();
  const [input, setInput] = useState<BrandInput>({ name: brand?.name ?? '', slug: brand?.slug ?? '', websiteUrl: brand?.websiteUrl ?? null });
  const [slugTouched, setSlugTouched] = useState(!!brand);
  const save = useAdminMutation(adminApi.saveBrand);
  const remove = useAdminMutation(adminApi.deleteBrand);
  const errors = fieldErrors(save.error);

  const submit = (event: FormEvent) => {
    event.preventDefault();
    save.mutate({ id: brand?.id, input }, { onSuccess: onDone });
  };

  return (
    <Panel title={brand ? t('admin.brands.edit', { name: brand.name }) : t('admin.brands.new')}>
      <form onSubmit={submit} className="grid gap-4 sm:grid-cols-3" noValidate>
        <Field id="brand-name" label={t('admin.fields.name')} error={errors.name}>
          <input id="brand-name" required value={input.name} className={inputClass}
            onChange={(e) => setInput((i) => ({ ...i, name: e.target.value, slug: slugTouched ? i.slug : slugify(e.target.value) }))} />
        </Field>
        <Field id="brand-slug" label={t('admin.fields.slug')} error={errors.slug}>
          <input id="brand-slug" required value={input.slug} className={inputClass}
            onChange={(e) => { setSlugTouched(true); setInput((i) => ({ ...i, slug: e.target.value })); }} />
        </Field>
        <Field id="brand-website" label={t('admin.fields.website')} error={errors.websiteurl}>
          <input id="brand-website" type="url" value={input.websiteUrl ?? ''} className={inputClass}
            onChange={(e) => setInput((i) => ({ ...i, websiteUrl: toNull(e.target.value) }))} />
        </Field>
        <div className="flex flex-wrap items-center gap-2 sm:col-span-3">
          <button type="submit" className={buttonPrimary} disabled={save.isPending}>{t('admin.save')}</button>
          <button type="button" className={buttonSecondary} onClick={onDone}>{t('admin.cancel')}</button>
          {brand && isAdmin(me) && (
            <button type="button" className={buttonDanger} disabled={remove.isPending} onClick={() => remove.mutate(brand.id, { onSuccess: onDone })}>{t('admin.delete')}</button>
          )}
          {save.error && Object.keys(errors).length === 0 && <p role="alert" className="text-sm text-coral-dark">{problemMessage(save.error, t('common.error'))}</p>}
        </div>
      </form>
    </Panel>
  );
}
