import { type FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router';
import {
  accountApi, type AlertPreferences, type AlertSettings, type FavouriteKind, useAccountMutation, useAlertSettings, useConsents,
  useFavourites, useToggleFavourite,
} from '../../api/account';
import { useCategories } from '../../api/admin';
import { isStaff, type Me, useLogout, useMe } from '../../api/auth';
import { saleTypes } from '../../api/types';
import { ErrorState, LoadingState } from '../../components/ui/States';
import { formatDate } from '../../lib/format';
import { buttonDanger, buttonPrimary, buttonSecondary, Field, fieldErrors, inputClass, Panel, problemMessage, toNull } from '../admin/ui';
import { useQueryClient } from '@tanstack/react-query';

export function AccountPage() {
  const { t } = useTranslation();
  const me = useMe();
  const [params] = useSearchParams();

  if (me.isPending) return <LoadingState />;
  if (!me.data) return <Navigate to="/login?returnTo=%2Faccount" replace />;

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="font-display text-3xl font-semibold">{t('account.title')}</h1>
          <p className="text-sm text-ink-soft">{t('account.signedInAs', { email: me.data.email })}</p>
        </div>
        <SignOutButton />
      </div>
      {isStaff(me.data) && (
        <Link to="/admin" className={`${buttonPrimary} self-start`}>{t('account.toAdmin')}</Link>
      )}
      {params.get('welcome') && <p role="status" className="rounded-xl bg-emerald-50 px-4 py-3 text-sm text-emerald-900">{t('account.welcome')}</p>}
      <AlertsPanel />
      <FavouritesPanel />
      <ProfilePanel me={me.data} />
      <PrivacyPanel me={me.data} />
    </div>
  );
}

function SignOutButton() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const logout = useLogout();
  return (
    <button type="button" className={buttonSecondary} disabled={logout.isPending}
      onClick={() => logout.mutate(undefined, { onSettled: () => void navigate('/login', { replace: true }) })}>
      {t('account.switchUser')}
    </button>
  );
}

// ------------------------------------------------------------------ alerts

function AlertsPanel() {
  const { t } = useTranslation();
  const settings = useAlertSettings();
  if (settings.isPending) return <LoadingState />;
  if (settings.isError) return <ErrorState onRetry={() => void settings.refetch()} />;
  return (
    <>
      {settings.data.canReceive && <NothingFollowedHint />}
      <AlertsForm key={JSON.stringify(settings.data.preferences)} settings={settings.data} title={t('alerts.title')} />
    </>
  );
}

/** Alerts are only about followed retailers, brands and stores: say so when nothing is followed yet. */
function NothingFollowedHint() {
  const { t } = useTranslation();
  const favourites = useFavourites();
  const f = favourites.data;
  if (!f || f.retailers.length + f.brands.length + f.stores.length > 0) return null;
  return (
    <p role="status" className="rounded-xl border border-amber-300 bg-amber-50 px-4 py-3 text-sm text-amber-900">
      {t('alerts.nothingFollowed')} <Link to="/sales" className="font-semibold underline">{t('nav.sales')}</Link>
    </p>
  );
}

function AlertsForm({ settings, title }: { settings: AlertSettings; title: string }) {
  const { t, i18n } = useTranslation();
  const categories = useCategories(i18n.resolvedLanguage ?? 'de');
  const [prefs, setPrefs] = useState<AlertPreferences>(settings.preferences);
  const [postcode, setPostcode] = useState(settings.preferences.homePostcode ?? '');
  const [minDiscount, setMinDiscount] = useState(settings.preferences.minDiscountPct?.toString() ?? '');
  const save = useAccountMutation(accountApi.saveAlerts);
  const consent = useAccountMutation(accountApi.setAlertsConsent);
  const errors = fieldErrors(save.error);
  const set = <K extends keyof AlertPreferences>(key: K, value: AlertPreferences[K]) => setPrefs((p) => ({ ...p, [key]: value }));
  const toggleIn = <T,>(list: T[], value: T) => (list.includes(value) ? list.filter((v) => v !== value) : [...list, value]);

  const submit = (event: FormEvent) => {
    event.preventDefault();
    save.mutate({ ...prefs, homePostcode: toNull(postcode), minDiscountPct: minDiscount.trim() ? Number(minDiscount) : null });
  };

  return (
    <section id="alerts" aria-labelledby="alerts-title" className="flex flex-col gap-4 rounded-2xl border border-line bg-white p-5">
      <h2 id="alerts-title" className="font-display text-lg font-semibold">{title}</h2>

      <div className="rounded-xl bg-paper p-4 text-sm">
        {!settings.emailConfirmed ? (
          <p>{t('alerts.confirmEmailFirst')}</p>
        ) : settings.consent === 'active' ? (
          <div className="flex flex-wrap items-center justify-between gap-3">
            <p>
              <span className="font-semibold text-emerald-800">{t('alerts.consentActive')}</span>
              {settings.consentSince && <> · {t('alerts.since', { date: formatDate(settings.consentSince, i18n.resolvedLanguage ?? 'de') })}</>}
            </p>
            <button type="button" className={buttonSecondary} disabled={consent.isPending} onClick={() => consent.mutate(false)}>
              {t('alerts.withdraw')}
            </button>
          </div>
        ) : settings.consent === 'pending' ? (
          <div className="flex flex-wrap items-center justify-between gap-3">
            <p role="status">{t('alerts.consentPending')}</p>
            <button type="button" className={buttonSecondary} disabled={consent.isPending} onClick={() => consent.mutate(true)}>
              {t('alerts.resendOptIn')}
            </button>
          </div>
        ) : (
          <div className="flex flex-col gap-3">
            <p>{t('alerts.consentText')}</p>
            <button type="button" className={`${buttonPrimary} self-start`} disabled={consent.isPending} onClick={() => consent.mutate(true)}>
              {t('alerts.activate')}
            </button>
          </div>
        )}
        {consent.error && <p role="alert" className="mt-2 text-coral-dark">{problemMessage(consent.error, t('common.error'))}</p>}
      </div>

      <form onSubmit={submit} noValidate className="flex flex-col gap-4 text-sm">
        <fieldset className="flex flex-col gap-2">
          <legend className="mb-1 text-xs font-semibold text-ink-soft">{t('alerts.what')}</legend>
          <label className="flex items-center gap-2">
            <input type="checkbox" checked={prefs.emailEnabled} onChange={(e) => set('emailEnabled', e.target.checked)} />
            {t('alerts.emailEnabled')}
          </label>
          <label className="flex items-center gap-2">
            <input type="checkbox" checked={prefs.notifyNewSales} onChange={(e) => set('notifyNewSales', e.target.checked)} />
            {t('alerts.newSales')}
          </label>
          <label className="flex flex-wrap items-center gap-2">
            <input type="checkbox" checked={prefs.notifyEndingSoon} onChange={(e) => set('notifyEndingSoon', e.target.checked)} />
            {t('alerts.endingSoon')}
            <select aria-label={t('alerts.endingSoonHours')} value={prefs.endingSoonHours} className={`${inputClass} w-auto`}
              onChange={(e) => set('endingSoonHours', Number(e.target.value))}>
              {[6, 12, 24, 48, 72].map((h) => <option key={h} value={h}>{t('alerts.hoursBefore', { count: h })}</option>)}
            </select>
          </label>
        </fieldset>

        <div className="grid gap-4 sm:grid-cols-2">
          <Field id="alerts-frequency" label={t('alerts.frequency')}>
            <select id="alerts-frequency" className={inputClass} value={prefs.frequency}
              onChange={(e) => set('frequency', e.target.value as AlertPreferences['frequency'])}>
              <option value="instant">{t('alerts.instant')}</option>
              <option value="dailyDigest">{t('alerts.daily')}</option>
            </select>
          </Field>
          {prefs.frequency === 'dailyDigest' && (
            <Field id="alerts-hour" label={t('alerts.digestHour')}>
              <select id="alerts-hour" className={inputClass} value={prefs.digestHour} onChange={(e) => set('digestHour', Number(e.target.value))}>
                {Array.from({ length: 24 }, (_, h) => <option key={h} value={h}>{`${String(h).padStart(2, '0')}:00`}</option>)}
              </select>
            </Field>
          )}
          <Field id="alerts-max" label={t('alerts.maxPerDay')}>
            <select id="alerts-max" className={inputClass} value={prefs.maxEmailsPerDay} onChange={(e) => set('maxEmailsPerDay', Number(e.target.value))}>
              {[1, 2, 3, 5, 10].map((n) => <option key={n} value={n}>{n}</option>)}
            </select>
          </Field>
          <Field id="alerts-min" label={t('alerts.minDiscount')} error={errors.mindiscountpct}>
            <input id="alerts-min" inputMode="numeric" className={inputClass} value={minDiscount} placeholder="—"
              onChange={(e) => setMinDiscount(e.target.value.replace(/\D/g, ''))} />
          </Field>
          <Field id="alerts-postcode" label={t('alerts.homePostcode')} error={errors.homepostcode} hint={t('alerts.homePostcodeHint')}>
            <input id="alerts-postcode" inputMode="numeric" maxLength={5} className={inputClass} value={postcode} aria-invalid={!!errors.homepostcode}
              onChange={(e) => setPostcode(e.target.value.replace(/\D/g, ''))} />
          </Field>
          <Field id="alerts-radius" label={t('alerts.radius')}>
            <select id="alerts-radius" className={inputClass} value={prefs.radiusKm} onChange={(e) => set('radiusKm', Number(e.target.value))}>
              {[2, 5, 10, 20, 50].map((km) => <option key={km} value={km}>{km} km</option>)}
            </select>
          </Field>
        </div>
        <label className="flex items-center gap-2">
          <input type="checkbox" checked={prefs.includeOnline} onChange={(e) => set('includeOnline', e.target.checked)} />
          {t('alerts.includeOnline')}
        </label>

        <fieldset className="flex flex-col gap-2">
          <legend className="mb-1 text-xs font-semibold text-ink-soft">{t('alerts.saleTypes')}</legend>
          <div className="flex flex-wrap gap-3">
            {saleTypes.map((type) => (
              <label key={type} className="flex items-center gap-1.5">
                <input type="checkbox" checked={prefs.saleTypes.includes(type)} onChange={() => set('saleTypes', toggleIn(prefs.saleTypes, type))} />
                {t(`saleType.${type}`)}
              </label>
            ))}
          </div>
        </fieldset>
        <fieldset className="flex flex-col gap-2">
          <legend className="mb-1 text-xs font-semibold text-ink-soft">{t('alerts.categories')}</legend>
          <div className="flex flex-wrap gap-3">
            {categories.data?.map((c) => (
              <label key={c.id} className="flex items-center gap-1.5">
                <input type="checkbox" checked={prefs.categoryIds.includes(c.id)} onChange={() => set('categoryIds', toggleIn(prefs.categoryIds, c.id))} />
                {c.name}
              </label>
            ))}
          </div>
          <p className="text-xs text-ink-soft">{t('alerts.emptyMeansAll')}</p>
        </fieldset>

        {save.error && Object.keys(errors).length === 0 && <p role="alert" className="text-coral-dark">{problemMessage(save.error, t('common.error'))}</p>}
        {save.isSuccess && <p role="status" className="text-emerald-800">{t('account.saved')}</p>}
        <button type="submit" className={`${buttonPrimary} self-start`} disabled={save.isPending}>{t('admin.save')}</button>
      </form>
    </section>
  );
}

// ------------------------------------------------------------------ favourites

function FavouritesPanel() {
  const { t } = useTranslation();
  const favourites = useFavourites();
  const toggle = useToggleFavourite();
  const remove = (kind: FavouriteKind, id: string) => toggle.mutate({ kind, id, on: false });

  const empty = favourites.data && favourites.data.retailers.length + favourites.data.brands.length + favourites.data.stores.length === 0;
  return (
    <Panel title={t('account.favourites')}>
      {favourites.isPending ? (
        <LoadingState />
      ) : empty ? (
        <p className="text-sm text-ink-soft">{t('account.noFavourites')} <Link to="/sales" className="text-coral-dark hover:underline">{t('nav.sales')}</Link></p>
      ) : (
        <div className="grid gap-4 md:grid-cols-3">
          {([
            ['retailers', favourites.data?.retailers.map((r) => ({ id: r.id, label: r.name, to: `/retailers/${r.slug}` }))],
            ['brands', favourites.data?.brands.map((b) => ({ id: b.id, label: b.name, to: null }))],
            ['stores', favourites.data?.stores.map((s) => ({ id: s.id, label: `${s.retailerName} · ${s.name}`, to: `/stores/${s.id}` }))],
          ] as const).map(([kind, items]) => (
            <div key={kind}>
              <h3 className="mb-2 text-xs font-semibold text-ink-soft uppercase">{t(`account.favouriteKinds.${kind}`)}</h3>
              {!items?.length ? (
                <p className="text-sm text-ink-soft">—</p>
              ) : (
                <ul className="flex flex-col gap-1 text-sm">
                  {items.map((item) => (
                    <li key={item.id} className="flex items-center justify-between gap-2">
                      {item.to ? <Link to={item.to} className="hover:underline">{item.label}</Link> : <span>{item.label}</span>}
                      <button type="button" className="text-xs text-coral-dark hover:underline" disabled={toggle.isPending}
                        aria-label={t('favourite.unfollowNamed', { name: item.label })} onClick={() => remove(kind, item.id)}>
                        {t('account.remove')}
                      </button>
                    </li>
                  ))}
                </ul>
              )}
            </div>
          ))}
        </div>
      )}
    </Panel>
  );
}

// ------------------------------------------------------------------ profile

function ProfilePanel({ me }: { me: Me }) {
  const { t, i18n } = useTranslation();
  const queryClient = useQueryClient();
  const [name, setName] = useState(me.displayName ?? '');
  const [locale, setLocale] = useState(me.preferredLocale);
  const save = useAccountMutation(accountApi.updateProfile);

  return (
    <Panel title={t('account.profile')}>
      <form className="grid gap-4 sm:grid-cols-2" noValidate onSubmit={(e: FormEvent) => {
        e.preventDefault();
        save.mutate({ displayName: toNull(name), preferredLocale: locale }, {
          onSuccess: (updated) => {
            queryClient.setQueryData(['me'], updated);
            void i18n.changeLanguage(updated.preferredLocale);
          },
        });
      }}>
        <Field id="profile-name" label={t('register.displayName')}>
          <input id="profile-name" className={inputClass} value={name} onChange={(e) => setName(e.target.value)} />
        </Field>
        <Field id="profile-locale" label={t('account.language')} hint={t('account.languageHint')}>
          <select id="profile-locale" className={inputClass} value={locale} onChange={(e) => setLocale(e.target.value)}>
            <option value="de">Deutsch</option>
            <option value="en">English</option>
          </select>
        </Field>
        <div className="flex items-center gap-3 sm:col-span-2">
          <button type="submit" className={buttonPrimary} disabled={save.isPending}>{t('admin.save')}</button>
          {save.isSuccess && <span role="status" className="text-sm text-emerald-800">{t('account.saved')}</span>}
        </div>
      </form>
    </Panel>
  );
}

// ------------------------------------------------------------------ privacy

function PrivacyPanel({ me }: { me: Me }) {
  const { t, i18n } = useTranslation();
  const navigate = useNavigate();
  const consents = useConsents();
  const logout = useLogout();
  const [confirming, setConfirming] = useState(false);
  const [password, setPassword] = useState('');
  const remove = useAccountMutation(accountApi.deleteAccount);
  const errors = fieldErrors(remove.error);
  const staff = isStaff(me);

  return (
    <Panel title={t('account.privacy')}>
      <div className="flex flex-col gap-2 text-sm">
        <p className="text-ink-soft">{t('account.exportHint')}</p>
        <a href="/api/v1/me/export" download className={`${buttonSecondary} self-start`}>{t('account.export')}</a>
      </div>

      {consents.data && consents.data.length > 0 && (
        <details className="text-sm">
          <summary className="cursor-pointer text-ink-soft">{t('account.consentHistory')}</summary>
          <ul className="mt-2 flex flex-col gap-1">
            {consents.data.map((c) => (
              <li key={c.createdAt + c.source}>
                {formatDate(c.createdAt, i18n.resolvedLanguage ?? 'de', true)} · {c.granted ? t('account.granted') : t('account.withdrawn')} ·{' '}
                {t(`account.consentSource.${c.source}`)} · <span className="font-mono text-xs">{c.policyVersion}</span>
              </li>
            ))}
          </ul>
        </details>
      )}

      <div className="flex flex-col gap-3 border-t border-line pt-4 text-sm">
        <h3 className="font-semibold">{t('account.deleteTitle')}</h3>
        {staff ? (
          <p className="text-ink-soft">{t('account.deleteStaff')}</p>
        ) : !confirming ? (
          <>
            <p className="text-ink-soft">{t('account.deleteHint')}</p>
            <button type="button" className={`${buttonDanger} self-start`} onClick={() => setConfirming(true)}>{t('account.delete')}</button>
          </>
        ) : (
          <form className="flex flex-col gap-3 sm:max-w-sm" noValidate onSubmit={(e: FormEvent) => {
            e.preventDefault();
            remove.mutate(password, {
              onSuccess: () => logout.mutate(undefined, { onSettled: () => void navigate('/?deleted=1', { replace: true }) }),
            });
          }}>
            <Field id="delete-password" label={t('account.deletePassword')} error={errors.password}>
              <input id="delete-password" type="password" autoComplete="current-password" className={inputClass} value={password}
                aria-invalid={!!errors.password} onChange={(e) => setPassword(e.target.value)} />
            </Field>
            <button type="submit" className={`${buttonDanger} self-start`} disabled={!password || remove.isPending}>
              {t('account.deleteConfirm')}
            </button>
          </form>
        )}
      </div>
    </Panel>
  );
}
