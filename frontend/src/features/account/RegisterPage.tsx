import { type FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, Navigate } from 'react-router';
import { accountApi } from '../../api/account';
import { useMe } from '../../api/auth';
import { buttonPrimary, Field, fieldErrors, inputClass, problemMessage, toNull } from '../admin/ui';
import { useMutation } from '@tanstack/react-query';

export function RegisterPage() {
  const { t, i18n } = useTranslation();
  const me = useMe();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [displayName, setDisplayName] = useState('');
  const [accepted, setAccepted] = useState(false);
  const register = useMutation({ mutationFn: accountApi.register });
  const errors = fieldErrors(register.error);
  const general = register.error && Object.keys(errors).length === 0 ? problemMessage(register.error, t('common.error')) : null;

  if (me.data) return <Navigate to="/account" replace />;

  if (register.isSuccess) {
    return (
      <section className="mx-auto flex w-full max-w-md flex-col gap-3 rounded-3xl border border-line bg-white p-6 sm:p-8">
        <h1 className="font-display text-2xl font-semibold">{t('register.checkInboxTitle')}</h1>
        <p className="text-ink-soft">{t('register.checkInbox', { email })}</p>
      </section>
    );
  }

  const submit = (event: FormEvent) => {
    event.preventDefault();
    register.mutate({ email: email.trim(), password, displayName: toNull(displayName), preferredLocale: i18n.resolvedLanguage ?? 'de' });
  };

  return (
    <section className="mx-auto flex w-full max-w-md flex-col gap-5 rounded-3xl border border-line bg-white p-6 sm:p-8">
      <div>
        <h1 className="font-display text-2xl font-semibold">{t('register.title')}</h1>
        <p className="mt-1 text-sm text-ink-soft">{t('register.subtitle')}</p>
      </div>
      <form onSubmit={submit} className="flex flex-col gap-4" noValidate>
        <Field id="reg-email" label={t('auth.email')} error={errors.email}>
          <input id="reg-email" type="email" autoComplete="email" value={email} aria-invalid={!!errors.email}
            onChange={(e) => setEmail(e.target.value)} className={inputClass} />
        </Field>
        <Field id="reg-name" label={t('register.displayName')} hint={t('register.displayNameHint')}>
          <input id="reg-name" autoComplete="nickname" value={displayName} onChange={(e) => setDisplayName(e.target.value)} className={inputClass} />
        </Field>
        <Field id="reg-password" label={t('auth.password')} error={errors.password} hint={t('register.passwordHint')}>
          <input id="reg-password" type="password" autoComplete="new-password" value={password} aria-invalid={!!errors.password}
            onChange={(e) => setPassword(e.target.value)} className={inputClass} />
        </Field>
        <label className="flex items-start gap-2 text-sm">
          <input type="checkbox" checked={accepted} onChange={(e) => setAccepted(e.target.checked)} className="mt-1" />
          <span>
            {t('register.privacy')} <Link to="/privacy" className="text-coral-dark hover:underline">{t('footer.privacy')}</Link>
          </span>
        </label>
        {general && <p role="alert" className="text-sm font-medium text-coral-dark">{general}</p>}
        <button type="submit" disabled={register.isPending || !email || !password || !accepted} className={buttonPrimary}>
          {register.isPending ? t('common.loading') : t('register.submit')}
        </button>
      </form>
      <p className="text-sm text-ink-soft">
        {t('register.haveAccount')} <Link to="/login" className="font-semibold text-coral-dark hover:underline">{t('auth.submit')}</Link>
      </p>
    </section>
  );
}
