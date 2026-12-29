import { type FormEvent, useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate, useParams } from 'react-router';
import { isAdmin, useMe } from '../../api/auth';
import {
  type AdminSaleDetail,
  adminApi,
  type SaleInput,
  useAdminBrands,
  useAdminMutation,
  useAdminRetailers,
  useAdminSale,
  useAdminStores,
  useAuditLog,
  useCategories,
} from '../../api/admin';
import { type SaleChannel, type SaleType, saleTypes } from '../../api/types';
import { ErrorState, LoadingState } from '../../components/ui/States';
import { fromBerlinInput, toBerlinInput } from '../../lib/berlinTime';
import { formatDate } from '../../lib/format';
import { NotFoundPage } from '../placeholder/NotFoundPage';
import { ApiError } from '../../api/client';
import {
  buttonDanger, buttonPrimary, buttonSecondary, Field, fieldErrors, inputClass, Panel, problemMessage, StatusBadge, toNull, toNumberOrNull,
} from './ui';

const channels: SaleChannel[] = ['inStore', 'online', 'both'];

interface FormState {
  retailerId: string;
  title: string;
  description: string;
  language: 'de' | 'en';
  translationTitle: string;
  translationDescription: string;
  saleType: SaleType;
  channel: SaleChannel;
  discountMinPct: string;
  discountMaxPct: string;
  discountText: string;
  startsAt: string;
  endsAt: string;
  appliesToAllStores: boolean;
  storeIds: string[];
  brandIds: string[];
  categoryIds: string[];
  sourceUrl: string;
}

const emptyForm = (): FormState => ({
  retailerId: '', title: '', description: '', language: 'de', translationTitle: '', translationDescription: '',
  saleType: 'seasonal', channel: 'inStore', discountMinPct: '', discountMaxPct: '', discountText: '',
  startsAt: toBerlinInput(new Date().toISOString()), endsAt: '', appliesToAllStores: true,
  storeIds: [], brandIds: [], categoryIds: [], sourceUrl: '',
});

function fromSale(sale: AdminSaleDetail): FormState {
  const translation = sale.translations.find((t) => t.locale !== sale.language);
  return {
    retailerId: sale.retailerId, title: sale.title, description: sale.description ?? '',
    language: sale.language === 'en' ? 'en' : 'de',
    translationTitle: translation?.title ?? '', translationDescription: translation?.description ?? '',
    saleType: sale.saleType, channel: sale.channel,
    discountMinPct: sale.discountMinPct?.toString() ?? '', discountMaxPct: sale.discountMaxPct?.toString() ?? '',
    discountText: sale.discountText ?? '', startsAt: toBerlinInput(sale.startsAt), endsAt: toBerlinInput(sale.endsAt),
    appliesToAllStores: sale.appliesToAllStores, storeIds: sale.storeIds, brandIds: sale.brandIds, categoryIds: sale.categoryIds,
    sourceUrl: sale.sourceUrl,
  };
}

export function toSaleInput(form: FormState): SaleInput {
  const otherLocale = form.language === 'de' ? 'en' : 'de';
  return {
    retailerId: form.retailerId,
    title: form.title.trim(),
    description: toNull(form.description),
    language: form.language,
    translations: form.translationTitle.trim()
      ? [{ locale: otherLocale, title: form.translationTitle.trim(), description: toNull(form.translationDescription) }]
      : [],
    saleType: form.saleType,
    channel: form.channel,
    discountMinPct: toNumberOrNull(form.discountMinPct),
    discountMaxPct: toNumberOrNull(form.discountMaxPct),
    discountText: toNull(form.discountText),
    startsAt: fromBerlinInput(form.startsAt) ?? '',
    endsAt: fromBerlinInput(form.endsAt),
    appliesToAllStores: form.channel === 'online' || form.appliesToAllStores,
    storeIds: form.channel === 'online' || form.appliesToAllStores ? [] : form.storeIds,
    brandIds: form.brandIds,
    categoryIds: form.categoryIds,
    sourceUrl: form.sourceUrl.trim(),
  };
}

const toggle = (list: string[], id: string) => (list.includes(id) ? list.filter((x) => x !== id) : [...list, id]);

export function SaleEditorPage() {
  const { id } = useParams();
  const isNew = !id;
  const sale = useAdminSale(id);

  if (!isNew && sale.isPending) return <LoadingState />;
  if (!isNew && sale.error instanceof ApiError && sale.error.status === 404) return <NotFoundPage />;
  if (!isNew && (sale.isError || !sale.data)) return <ErrorState onRetry={() => void sale.refetch()} />;

  return <SaleEditor key={sale.data?.updatedAt ?? 'new'} sale={sale.data} />;
}

function SaleEditor({ sale }: { sale?: AdminSaleDetail }) {
  const { t, i18n } = useTranslation();
  const locale = i18n.resolvedLanguage ?? 'de';
  const navigate = useNavigate();
  const { data: me } = useMe();
  const admin = isAdmin(me);
  const [form, setForm] = useState<FormState>(() => (sale ? fromSale(sale) : emptyForm()));
  const [rejectNote, setRejectNote] = useState('');
  const [rejecting, setRejecting] = useState(false);
  const [confirmRemove, setConfirmRemove] = useState(false);

  const retailers = useAdminRetailers();
  const stores = useAdminStores(form.retailerId || undefined);
  const brands = useAdminBrands();
  const categories = useCategories(locale);
  const history = useAuditLog({ entityType: 'sales', entityId: sale?.id }, admin && !!sale);

  const save = useAdminMutation(adminApi.saveSale);
  const workflow = useAdminMutation(async (action: () => Promise<AdminSaleDetail>) => action());
  const errors = fieldErrors(save.error);
  const actionError = problemMessage(workflow.error, t('common.error'));
  const saveError = save.error && Object.keys(errors).length === 0 ? problemMessage(save.error, t('common.error')) : null;
  const readOnly = sale?.status === 'removed' || sale?.status === 'expired';

  // Store selection belongs to the retailer: reset it when the retailer changes.
  const retailerStores = useMemo(() => stores.data ?? [], [stores.data]);
  useEffect(() => {
    if (!stores.data) return;
    setForm((f) => ({ ...f, storeIds: f.storeIds.filter((sid) => retailerStores.some((s) => s.id === sid)) }));
  }, [stores.data, retailerStores]);

  const set = <K extends keyof FormState>(key: K, value: FormState[K]) => setForm((f) => ({ ...f, [key]: value }));
  const err = (name: string) => errors[name.toLowerCase()];

  const persist = async (thenSubmit: boolean) => {
    const saved = await save.mutateAsync({ id: sale?.id, input: toSaleInput(form) });
    const final = thenSubmit && (saved.status === 'draft' || saved.status === 'rejected') ? await adminApi.submitSale(saved.id) : saved;
    void navigate(`/admin/sales/${final.id}`, { replace: true });
  };

  const onSubmit = (event: FormEvent) => {
    event.preventDefault();
    void persist(false).catch(() => undefined);
  };

  const run = (action: () => Promise<AdminSaleDetail>) =>
    workflow.mutate(action, { onSuccess: (updated) => void navigate(`/admin/sales/${updated.id}`, { replace: true }) });

  const otherLanguage = form.language === 'de' ? 'en' : 'de';

  return (
    <div className="flex flex-col gap-5">
      <Link to="/admin/sales" className="text-sm font-medium text-ink-soft hover:text-ink">← {t('admin.nav.sales')}</Link>

      <div className="flex flex-wrap items-center gap-3">
        <h1 className="font-display text-3xl font-semibold">{sale ? sale.title : t('admin.sales.new')}</h1>
        {sale && <StatusBadge status={sale.status} />}
        {sale?.isVisibleNow && (
          <Link to={`/sales/${sale.id}`} className="text-sm font-semibold text-coral-dark hover:underline">{t('admin.sales.viewPublic')} ↗</Link>
        )}
      </div>

      {sale?.status === 'rejected' && sale.reviewNote && (
        <p role="note" className="rounded-2xl bg-coral/10 px-4 py-3 text-sm">
          <strong>{t('admin.sales.rejectedBecause')}</strong> {sale.reviewNote}
        </p>
      )}
      {sale?.isSample && <p role="note" className="rounded-2xl bg-amber-100 px-4 py-3 text-sm text-amber-900">{t('common.sampleNotice')}</p>}

      {sale && !readOnly && (
        <Panel title={t('admin.sales.workflow')}>
          <div className="flex flex-wrap gap-2">
            {(sale.status === 'draft' || sale.status === 'rejected') && (
              <button type="button" className={buttonPrimary} disabled={workflow.isPending} onClick={() => run(() => adminApi.submitSale(sale.id))}>
                {t('admin.sales.submit')}
              </button>
            )}
            {admin && sale.status === 'pendingReview' && (
              <>
                <button type="button" className={buttonPrimary} disabled={workflow.isPending} onClick={() => run(() => adminApi.approveSale(sale.id))}>
                  {t('admin.sales.approve')}
                </button>
                <button type="button" className={buttonSecondary} onClick={() => setRejecting((r) => !r)}>{t('admin.sales.reject')}</button>
              </>
            )}
            {admin && sale.status === 'published' && (
              <button type="button" className={buttonSecondary} disabled={workflow.isPending} onClick={() => run(() => adminApi.unpublishSale(sale.id))}>
                {t('admin.sales.unpublish')}
              </button>
            )}
            {admin && (confirmRemove ? (
              <button type="button" className={buttonDanger} disabled={workflow.isPending} onClick={() => run(() => adminApi.removeSale(sale.id))}>
                {t('admin.sales.confirmRemove')}
              </button>
            ) : (
              <button type="button" className={buttonDanger} onClick={() => setConfirmRemove(true)}>{t('admin.sales.remove')}</button>
            ))}
          </div>
          {rejecting && (
            <div className="flex flex-col gap-2">
              <Field id="reject-note" label={t('admin.sales.rejectNote')}>
                <textarea id="reject-note" rows={3} value={rejectNote} onChange={(e) => setRejectNote(e.target.value)} className={inputClass} />
              </Field>
              <button type="button" className={`${buttonDanger} self-start`} disabled={rejectNote.trim().length < 3 || workflow.isPending}
                onClick={() => run(() => adminApi.rejectSale({ id: sale.id, note: rejectNote.trim() }))}>
                {t('admin.sales.rejectConfirm')}
              </button>
            </div>
          )}
          {!admin && sale.status === 'published' && <p className="text-sm text-ink-soft">{t('admin.sales.editorEditHint')}</p>}
          {actionError && <p role="alert" className="text-sm font-medium text-coral-dark">{actionError}</p>}
        </Panel>
      )}

      <form onSubmit={onSubmit} className="flex flex-col gap-5" noValidate>
        <fieldset disabled={readOnly} className="flex flex-col gap-5">
          <Panel title={t('admin.sales.sectionBasics')}>
            <div className="grid gap-4 sm:grid-cols-2">
              <Field id="sale-retailer" label={t('admin.sales.retailer')} error={err('retailerId')}>
                <select id="sale-retailer" required value={form.retailerId} onChange={(e) => set('retailerId', e.target.value)} className={inputClass}>
                  <option value="">{t('admin.choose')}</option>
                  {retailers.data?.map((r) => <option key={r.id} value={r.id}>{r.name}</option>)}
                </select>
              </Field>
              <Field id="sale-language" label={t('admin.sales.language')}>
                <select id="sale-language" value={form.language} onChange={(e) => set('language', e.target.value as 'de' | 'en')} className={inputClass}>
                  <option value="de">Deutsch</option>
                  <option value="en">English</option>
                </select>
              </Field>
              <div className="sm:col-span-2">
                <Field id="sale-title" label={t('admin.sales.title')} error={err('title')}>
                  <input id="sale-title" required value={form.title} onChange={(e) => set('title', e.target.value)} className={inputClass} aria-invalid={!!err('title')} />
                </Field>
              </div>
              <div className="sm:col-span-2">
                <Field id="sale-description" label={t('admin.sales.description')} error={err('description')}>
                  <textarea id="sale-description" rows={3} value={form.description} onChange={(e) => set('description', e.target.value)} className={inputClass} />
                </Field>
              </div>
              <div className="sm:col-span-2">
                <Field id="sale-translation-title" label={t('admin.sales.translationTitle', { language: t(`admin.languages.${otherLanguage}`) })}
                  error={err('translations')} hint={t('admin.sales.translationHint')}>
                  <input id="sale-translation-title" value={form.translationTitle} onChange={(e) => set('translationTitle', e.target.value)} className={inputClass} />
                </Field>
              </div>
              <div className="sm:col-span-2">
                <Field id="sale-translation-description" label={t('admin.sales.translationDescription', { language: t(`admin.languages.${otherLanguage}`) })}>
                  <textarea id="sale-translation-description" rows={2} value={form.translationDescription} onChange={(e) => set('translationDescription', e.target.value)} className={inputClass} />
                </Field>
              </div>
              <div className="sm:col-span-2">
                <Field id="sale-source" label={t('admin.sales.sourceUrl')} error={err('sourceUrl')} hint={t('admin.sales.sourceHint')}>
                  <input id="sale-source" type="url" required value={form.sourceUrl} onChange={(e) => set('sourceUrl', e.target.value)}
                    placeholder="https://" className={inputClass} aria-invalid={!!err('sourceUrl')} />
                </Field>
              </div>
            </div>
          </Panel>

          <Panel title={t('admin.sales.sectionOffer')}>
            <div className="grid gap-4 sm:grid-cols-3">
              <Field id="sale-type" label={t('filters.saleTypes')}>
                <select id="sale-type" value={form.saleType} onChange={(e) => set('saleType', e.target.value as SaleType)} className={inputClass}>
                  {saleTypes.map((type) => <option key={type} value={type}>{t(`saleType.${type}`)}</option>)}
                </select>
              </Field>
              <Field id="sale-channel" label={t('sale.channel')}>
                <select id="sale-channel" value={form.channel} onChange={(e) => set('channel', e.target.value as SaleChannel)} className={inputClass}>
                  {channels.map((c) => <option key={c} value={c}>{t(`channel.${c}`)}</option>)}
                </select>
              </Field>
              <div />
              <Field id="sale-min" label={t('admin.sales.discountMin')} error={err('discountMinPct')}>
                <input id="sale-min" type="number" min={0} max={100} inputMode="numeric" value={form.discountMinPct} onChange={(e) => set('discountMinPct', e.target.value)} className={inputClass} />
              </Field>
              <Field id="sale-max" label={t('admin.sales.discountMax')} error={err('discountMaxPct')}>
                <input id="sale-max" type="number" min={0} max={100} inputMode="numeric" value={form.discountMaxPct} onChange={(e) => set('discountMaxPct', e.target.value)} className={inputClass} />
              </Field>
              <Field id="sale-discount-text" label={t('admin.sales.discountText')} error={err('discountText')} hint={t('admin.sales.discountTextHint')}>
                <input id="sale-discount-text" value={form.discountText} onChange={(e) => set('discountText', e.target.value)} className={inputClass} />
              </Field>
              <Field id="sale-starts" label={t('admin.sales.startsAt')} error={err('startsAt')}>
                <input id="sale-starts" type="datetime-local" required value={form.startsAt} onChange={(e) => set('startsAt', e.target.value)} className={inputClass} />
              </Field>
              <Field id="sale-ends" label={t('admin.sales.endsAt')} error={err('endsAt')} hint={t('admin.sales.endsHint')}>
                <input id="sale-ends" type="datetime-local" value={form.endsAt} onChange={(e) => set('endsAt', e.target.value)} className={inputClass} />
              </Field>
              <p className="self-end pb-2 text-xs text-ink-soft">{t('admin.sales.timeZoneHint')}</p>
            </div>
          </Panel>

          {form.channel !== 'online' && (
            <Panel title={t('sale.stores')}>
              <label className="flex items-center gap-2 text-sm">
                <input type="checkbox" checked={form.appliesToAllStores} onChange={(e) => set('appliesToAllStores', e.target.checked)} className="h-4 w-4 accent-coral" />
                {t('admin.sales.allStores')}
              </label>
              {!form.appliesToAllStores && (
                <fieldset className="flex flex-col gap-1.5">
                  <legend className="sr-only">{t('sale.stores')}</legend>
                  {!form.retailerId && <p className="text-sm text-ink-soft">{t('admin.sales.chooseRetailerFirst')}</p>}
                  {retailerStores.map((s) => (
                    <label key={s.id} className="flex items-center gap-2 text-sm">
                      <input type="checkbox" checked={form.storeIds.includes(s.id)} onChange={() => set('storeIds', toggle(form.storeIds, s.id))} className="h-4 w-4 accent-coral" />
                      {s.name} <span className="text-ink-soft">– {s.street} {s.houseNumber}, {s.postcode}</span>
                    </label>
                  ))}
                  {err('storeIds') && <p role="alert" className="text-xs font-medium text-coral-dark">{err('storeIds')}</p>}
                </fieldset>
              )}
            </Panel>
          )}

          <Panel title={t('admin.sales.sectionTags')}>
            <div className="grid gap-6 sm:grid-cols-2">
              <fieldset className="flex flex-col gap-1.5">
                <legend className="mb-1 text-xs font-semibold text-ink-soft">{t('filters.categories')}</legend>
                {categories.data?.map((c) => (
                  <label key={c.id} className="flex items-center gap-2 text-sm">
                    <input type="checkbox" checked={form.categoryIds.includes(c.id)} onChange={() => set('categoryIds', toggle(form.categoryIds, c.id))} className="h-4 w-4 accent-coral" />
                    {c.name}
                  </label>
                ))}
              </fieldset>
              <fieldset className="flex max-h-72 flex-col gap-1.5 overflow-y-auto">
                <legend className="mb-1 text-xs font-semibold text-ink-soft">{t('filters.brands')}</legend>
                {brands.data?.map((b) => (
                  <label key={b.id} className="flex items-center gap-2 text-sm">
                    <input type="checkbox" checked={form.brandIds.includes(b.id)} onChange={() => set('brandIds', toggle(form.brandIds, b.id))} className="h-4 w-4 accent-coral" />
                    {b.name}
                  </label>
                ))}
              </fieldset>
            </div>
          </Panel>

          {!readOnly && (
            <div className="flex flex-wrap items-center gap-2">
              <button type="submit" className={buttonPrimary} disabled={save.isPending}>
                {sale ? t('admin.save') : t('admin.sales.saveDraft')}
              </button>
              {(!sale || sale.status === 'draft' || sale.status === 'rejected') && (
                <button type="button" className={buttonSecondary} disabled={save.isPending}
                  onClick={() => void persist(true).catch(() => undefined)}>
                  {t('admin.sales.saveAndSubmit')}
                </button>
              )}
              {Object.keys(errors).length > 0 && <p role="alert" className="text-sm font-medium text-coral-dark">{t('admin.fixErrors')}</p>}
              {saveError && <p role="alert" className="text-sm font-medium text-coral-dark">{saveError}</p>}
            </div>
          )}
        </fieldset>
      </form>

      {sale && (
        <p className="text-xs text-ink-soft">
          {t('admin.sales.meta', {
            created: formatDate(sale.createdAt, locale, true),
            updated: formatDate(sale.updatedAt, locale, true),
            checked: formatDate(sale.lastCheckedAt, locale, true),
          })}
        </p>
      )}

      {admin && sale && history.data && history.data.items.length > 0 && (
        <Panel title={t('admin.audit.history')}>
          <ul className="divide-y divide-line text-sm">
            {history.data.items.map((entry) => (
              <li key={entry.id} className="py-2">
                <span className="font-medium">{t(`admin.audit.action.${entry.action}`)}</span>{' '}
                <span className="text-ink-soft">{entry.actorEmail ?? t('admin.audit.system')} · {formatDate(entry.at, locale, true)}</span>
              </li>
            ))}
          </ul>
        </Panel>
      )}
    </div>
  );
}
