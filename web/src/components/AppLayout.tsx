import { NavLink, Outlet } from 'react-router-dom';

export function AppLayout() {
  return (
    <div className="app-shell">
      <header className="app-header">
        <NavLink to="/" className="brand-lockup">
          <img src="/payping-logo.png" alt="" />
          PayPing
        </NavLink>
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
