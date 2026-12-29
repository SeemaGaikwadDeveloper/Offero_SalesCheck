import { useTranslation } from 'react-i18next';
import { NavLink, useNavigate } from 'react-router';
import { isStaff, useLogout, useMe } from '../api/auth';
import { LanguageSwitcher } from './LanguageSwitcher';
import { Logo } from './Logo';

type NavItem = { to: string; key: string };

const navClass = ({ isActive }: { isActive: boolean }) =>
  `rounded-full px-3 py-1.5 transition-colors ${isActive ? 'bg-coral text-white' : 'hover:bg-ink/5'}`;

export function Header() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { data: me } = useMe();
  const logout = useLogout();

  const items: NavItem[] = [
    { to: '/sales', key: 'nav.sales' },
    { to: '/stores', key: 'nav.stores' },
    ...(me ? [{ to: '/account', key: 'nav.account' }] : [{ to: '/login', key: 'nav.login' }]),
    ...(isStaff(me) ? [{ to: '/admin', key: 'nav.admin' }] : []),
  ];

  return (
    <header className="sticky top-0 z-20 border-b border-line bg-paper/90 backdrop-blur">
      <div className="mx-auto flex max-w-6xl items-center gap-4 px-4 py-3 sm:px-6">
        <Logo />
        <span className="hidden rounded-full bg-ink/5 px-3 py-1 text-xs font-medium text-ink-soft sm:inline">
          {t('city.current', { city: t('city.berlin') })}
        </span>
        <nav aria-label={t('a11y.mainNav')} className="ml-auto">
          <ul className="flex items-center gap-1 text-sm font-medium sm:gap-3">
            {items.map((item) => (
              <li key={item.to}>
                <NavLink to={item.to} className={navClass}>{t(item.key)}</NavLink>
              </li>
            ))}
            {me && (
              <li>
                <button
                  type="button"
                  title={me.email}
                  disabled={logout.isPending}
                  onClick={() => logout.mutate(undefined, { onSettled: () => void navigate('/') })}
                  className="rounded-full px-3 py-1.5 text-ink-soft transition-colors hover:bg-ink/5 hover:text-ink"
                >
                  {t('auth.logout')}
                </button>
              </li>
            )}
          </ul>
        </nav>
        <LanguageSwitcher />
      </div>
    </header>
  );
}
