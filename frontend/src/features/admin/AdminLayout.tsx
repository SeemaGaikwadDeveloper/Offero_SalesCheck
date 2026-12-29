import { useTranslation } from 'react-i18next';
import { NavLink, Outlet, useNavigate } from 'react-router';
import { isAdmin, useLogout, useMe } from '../../api/auth';
import { RequireStaff } from './RequireStaff';

const links = [
  { to: '/admin', key: 'admin.nav.dashboard', end: true },
  { to: '/admin/sales', key: 'admin.nav.sales' },
  { to: '/admin/retailers', key: 'admin.nav.retailers' },
  { to: '/admin/stores', key: 'admin.nav.stores' },
  { to: '/admin/brands', key: 'admin.nav.brands' },
  { to: '/admin/data-sources', key: 'admin.nav.dataSources' },
  { to: '/admin/duplicates', key: 'admin.nav.duplicates' },
] as const;

export function AdminLayout() {
  return (
    <RequireStaff>
      <AdminShell />
    </RequireStaff>
  );
}

function AdminShell() {
  const { t } = useTranslation();
  const { data: me } = useMe();
  const logout = useLogout();
  const navigate = useNavigate();

  const navClass = ({ isActive }: { isActive: boolean }) =>
    `block rounded-lg px-3 py-2 text-sm font-medium ${isActive ? 'bg-ink text-white' : 'hover:bg-ink/5'}`;

  return (
    <div className="grid gap-6 lg:grid-cols-[220px_1fr]">
      <aside className="flex flex-col gap-4">
        <div className="rounded-2xl border border-line bg-white p-4">
          <p className="text-xs font-semibold tracking-wide text-ink-soft uppercase">{t('admin.title')}</p>
          <p className="mt-1 truncate text-sm font-medium" title={me?.email}>{me?.displayName ?? me?.email}</p>
          <p className="text-xs text-ink-soft">{me?.roles.map((r) => t(`admin.role.${r}`, r)).join(', ')}</p>
          <button
            type="button"
            onClick={() => logout.mutate(undefined, { onSettled: () => void navigate('/') })}
            className="mt-3 text-sm font-semibold text-coral-dark hover:underline"
          >
            {t('auth.logout')}
          </button>
        </div>
        <nav aria-label={t('admin.title')}>
          <ul className="flex flex-row flex-wrap gap-1 lg:flex-col">
            {links.map((link) => (
              <li key={link.to}>
                <NavLink to={link.to} end={'end' in link} className={navClass}>{t(link.key)}</NavLink>
              </li>
            ))}
            {isAdmin(me) && (
              <li>
                <NavLink to="/admin/audit" className={navClass}>{t('admin.nav.audit')}</NavLink>
              </li>
            )}
          </ul>
        </nav>
      </aside>
      <div className="min-w-0">
        <Outlet />
      </div>
    </div>
  );
}
