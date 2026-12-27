import { useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { dateTime } from '../format'
import { useNotifications } from '../notifications/useNotifications'

export function NotificationBell() {
  const { items, unread, live, markAllRead } = useNotifications(true)
  const [open, setOpen] = useState(false)
  const ref = useRef<HTMLDivElement>(null)
  const navigate = useNavigate()

  useEffect(() => {
    // Dışarı tıklayınca veya Esc ile kapan
    const onClick = (e: MouseEvent) => ref.current && !ref.current.contains(e.target as Node) && setOpen(false)
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && setOpen(false)
    document.addEventListener('mousedown', onClick)
    document.addEventListener('keydown', onKey)
    return () => {
      document.removeEventListener('mousedown', onClick)
      document.removeEventListener('keydown', onKey)
    }
  }, [])

  return (
    <div className="bell" ref={ref}>
      <button
        className="icon-button"
        aria-label={`Bildirimler, ${unread} okunmamış`}
        aria-expanded={open}
        onClick={() => setOpen((o) => !o)}
        title={live ? 'Anlık bildirimler bağlı' : 'Anlık bağlantı yok (yeniden deneniyor)'}
      >
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
          <path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9" />
          <path d="M10.3 21a1.94 1.94 0 0 0 3.4 0" />
        </svg>
        {unread > 0 && <span className="badge">{unread > 99 ? '99+' : unread}</span>}
        <span className={`live-dot ${live ? 'on' : ''}`} aria-hidden="true" />
      </button>
      {open && (
        <div className="dropdown" role="dialog" aria-label="Bildirimler">
          <div className="dropdown-head">
            <strong>Bildirimler</strong>
            {unread > 0 && (
              <button className="link-button" onClick={() => void markAllRead()}>
                Tümünü okundu say
              </button>
            )}
          </div>
          {items.length === 0 && <p className="muted pad">Bildirim yok.</p>}
          <ul className="notification-list">
            {items.map((n) => (
              <li key={n.id} className={n.isRead ? '' : 'unread'}>
                <button
                  onClick={() => {
                    setOpen(false)
                    if (n.link?.startsWith('/companies') || n.link === '/board') navigate(n.link)
                    else if (n.link?.startsWith('/deals')) navigate('/board')
                  }}
                >
                  <span className="n-title">{n.title}</span>
                  <span className="n-message">{n.message}</span>
                  <span className="n-time">{dateTime(n.createdAt)}</span>
                </button>
              </li>
            ))}
          </ul>
        </div>
      )}
    </div>
  )
}
