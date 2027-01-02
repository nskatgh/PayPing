import { NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom';
import { useSession } from '../auth/SessionProvider';
import { pressDashboardStatus } from '../navigation/dashboardStatus';
import { DashboardStatusButton } from './DashboardStatusButton';

export function AppLayout() {
  const location = useLocation();
  const navigate = useNavigate();
  const { gmail } = useSession();
  const onDashboard = location.pathname === '/';

  return (
    <div className="app-shell">
      <header className="app-header">
        <NavLink to="/" className="brand-lockup">
          <img src="/payping-logo.png" alt="" />
          PayPing
        </NavLink>
        {onDashboard ? (
          <DashboardStatusButton
            onPress={() => {
              if (gmail?.status === 'connected') {
                pressDashboardStatus();
                return;
              }
              navigate('/gmail');
            }}
          />
        ) : null}
      </header>
      <Outlet />
      <nav className="tabbar" aria-label="Main">
        <NavLink to="/" end>
          Dashboard
        </NavLink>
        <NavLink to="/transactions">Transactions</NavLink>
        <NavLink to="/settings">Settings</NavLink>
      </nav>
    </div>
  );
}
