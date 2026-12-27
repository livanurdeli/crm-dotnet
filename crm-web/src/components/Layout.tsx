import { NavLink, Outlet } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'
import { NotificationBell } from './NotificationBell'

const ROLE_LABELS = { Admin: 'Yönetici', SalesManager: 'Satış Müdürü', SalesRep: 'Satış Temsilcisi' } as const

export function Layout() {
  const { user, logout } = useAuth()
  return (
    <div className="app">
      <header className="topbar">
        <span className="brand">CRM</span>
        <nav>
          <NavLink to="/dashboard">Panel</NavLink>
          <NavLink to="/companies">Firmalar</NavLink>
          <NavLink to="/board">Satış Hunisi</NavLink>
        </nav>
        <div className="spacer" />
        <NotificationBell />
        {user && (
          <span className="user">
            {user.firstName} {user.lastName}
            <small>{ROLE_LABELS[user.role]}</small>
          </span>
        )}
        <button className="button ghost" onClick={() => void logout()}>
          Çıkış
        </button>
      </header>
      <main>
        <Outlet />
      </main>
    </div>
  )
}
