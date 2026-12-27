import { useCallback, useEffect, useState } from 'react'
import { HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr'
import { api, getFreshAccessToken } from '../api/client'
import type { AppNotification, PagedResult } from '../api/types'

// Bildirimler: açılışta son 10 + okunmamış sayısı REST ile, sonrası SignalR ile anlık.
// Bağlantı koparsa (Wi-Fi, sunucu yeniden başladı) withAutomaticReconnect 0, 2, 10, 30 sn sonra tekrar dener;
// yeniden bağlanınca kaçırılanlar için listeyi REST'ten tazeleriz (SignalR kaçırılan mesajı saklamaz).
export function useNotifications(enabled: boolean) {
  const [items, setItems] = useState<AppNotification[]>([])
  const [unread, setUnread] = useState(0)
  const [live, setLive] = useState(false)

  const reload = useCallback(async () => {
    const [page, count] = await Promise.all([
      api<PagedResult<AppNotification>>('/api/notifications?pageSize=10'),
      api<{ count: number } | number>('/api/notifications/unread-count'),
    ])
    setItems(page.items)
    setUnread(typeof count === 'number' ? count : count.count)
  }, [])

  useEffect(() => {
    if (!enabled) return
    const connection = new HubConnectionBuilder()
      // Tarayıcı WebSocket'e başlık ekleyemez: token query string'de (?access_token=) gider, API sadece /hubs'ta kabul eder.
      // Factory her (yeniden) bağlanmada çağrılır → süresi dolmuş token'la bağlanılmaz.
      .withUrl('/hubs/notifications', { accessTokenFactory: async () => (await getFreshAccessToken()) ?? '' })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build()

    connection.on('notification', (n: AppNotification) => {
      setItems((prev) => [n, ...prev].slice(0, 10))
      setUnread((u) => u + 1)
    })
    connection.onreconnecting(() => setLive(false))
    connection.onreconnected(() => {
      setLive(true)
      void reload()
    })
    connection.onclose(() => setLive(false))

    // İlk liste (REST). Sonuç asenkron gelir; senkron setState yok.
    const initial = setTimeout(() => void reload().catch(() => undefined), 0)
    connection
      .start()
      .then(() => setLive(true))
      .catch(() => setLive(false))
    return () => {
      clearTimeout(initial)
      if (connection.state !== HubConnectionState.Disconnected) void connection.stop()
    }
  }, [enabled, reload])

  const markAllRead = useCallback(async () => {
    await api('/api/notifications/read-all', { method: 'POST' })
    setItems((prev) => prev.map((n) => ({ ...n, isRead: true })))
    setUnread(0)
  }, [])

  return { items, unread, live, markAllRead }
}
