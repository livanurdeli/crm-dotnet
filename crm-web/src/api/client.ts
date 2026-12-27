import type { AuthResponse } from './types'

// API istemcisi + token yönetimi.
//
// - Access token (15 dk) sadece BELLEKTE: sayfadaki bir XSS açığı localStorage'ı okuyabilir, bellekteki değişkeni
//   kalıcı olarak çalamaz (sekme kapanınca biter).
// - Refresh token (7 gün) localStorage'da: sayfa yenilenince oturum açık kalsın diye. Ödünleşim: XSS durumunda çalınabilir.
//   Daha güvenlisi httpOnly + Secure + SameSite cookie'dir (JS hiç göremez); bunun için API'nin refresh token'ı
//   cookie olarak vermesi gerekir. Sonraki iyileştirme olarak README'de.
// - 401 gelirse BİR kez refresh dener ve isteği tekrarlar. Aynı anda 5 istek 401 alırsa 5 refresh değil 1 refresh
//   yapılır (single-flight): diğerleri aynı Promise'i bekler. Refresh token tek kullanımlık olduğu için bu şart.

const REFRESH_KEY = 'crm.refreshToken'

let accessToken: string | null = null
let accessTokenExpiresAt = 0
let refreshing: Promise<AuthResponse | null> | null = null
const listeners = new Set<(auth: AuthResponse | null) => void>()

export function onAuthChange(listener: (auth: AuthResponse | null) => void): () => void {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

export function setSession(auth: AuthResponse | null): void {
  accessToken = auth?.accessToken ?? null
  accessTokenExpiresAt = auth ? Date.parse(auth.accessTokenExpiresAt) : 0
  if (auth) localStorage.setItem(REFRESH_KEY, auth.refreshToken)
  else localStorage.removeItem(REFRESH_KEY)
  listeners.forEach((l) => l(auth))
}

export function hasStoredSession(): boolean {
  return localStorage.getItem(REFRESH_KEY) !== null
}

export function storedRefreshToken(): string | null {
  return localStorage.getItem(REFRESH_KEY)
}

// Yeni token çifti al. Eşzamanlı çağrılar aynı isteği paylaşır.
export function refreshSession(): Promise<AuthResponse | null> {
  if (!refreshing) {
    refreshing = (async () => {
      const refreshToken = localStorage.getItem(REFRESH_KEY)
      if (!refreshToken) return null
      const response = await fetch('/api/auth/refresh', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken }),
      })
      const auth = response.ok ? ((await response.json()) as AuthResponse) : null
      setSession(auth) // Başarısızsa (süresi dolmuş/iptal) oturum kapanır → giriş ekranı
      return auth
    })().finally(() => {
      refreshing = null
    })
  }
  return refreshing
}

// SignalR gibi kendi bağlantısını kuranlar için: süresi dolmak üzereyse önce yenile
export async function getFreshAccessToken(): Promise<string | null> {
  if (accessToken && Date.now() < accessTokenExpiresAt - 30_000) return accessToken
  return (await refreshSession())?.accessToken ?? null
}

// API'nin ProblemDetails yanıtı (RFC 9457): title, detail, errors (doğrulama)
export class ApiError extends Error {
  readonly status: number
  readonly errors: Record<string, string[]> | undefined

  constructor(status: number, title: string, detail?: string, errors?: Record<string, string[]>) {
    super(detail ?? title)
    this.status = status
    this.errors = errors
  }
}

async function send(path: string, init: RequestInit): Promise<Response> {
  const headers = new Headers(init.headers)
  if (accessToken) headers.set('Authorization', `Bearer ${accessToken}`)
  return fetch(path, { ...init, headers })
}

export async function apiFetch(path: string, init: RequestInit = {}): Promise<Response> {
  if (!accessToken && hasStoredSession()) await refreshSession()
  let response = await send(path, init)
  if (response.status === 401 && hasStoredSession()) {
    if (await refreshSession()) response = await send(path, init) // Bir kez yeniden dene
  }
  if (!response.ok) {
    let problem: { title?: string; detail?: string; errors?: Record<string, string[]> } = {}
    try {
      problem = await response.json()
    } catch {
      /* gövdesiz hata */
    }
    const retryAfter = response.headers.get('Retry-After')
    const title = response.status === 429 && retryAfter ? `Çok fazla istek; ${retryAfter} sn sonra deneyin.` : problem.title ?? `HTTP ${response.status}`
    throw new ApiError(response.status, title, problem.detail, problem.errors)
  }
  return response
}

export async function api<T>(path: string, init: RequestInit = {}): Promise<T> {
  const response = await apiFetch(path, init)
  if (response.status === 204) return undefined as T
  return (await response.json()) as T
}

export function jsonBody(method: string, body: unknown): RequestInit {
  return { method, headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) }
}

// Dosya indirme: fetch (token başlığıyla) → Blob → geçici link. Dosya adı Content-Disposition'dan.
export async function download(path: string, fallbackName: string): Promise<void> {
  const response = await apiFetch(path)
  const disposition = response.headers.get('Content-Disposition') ?? ''
  const match = /filename\*=UTF-8''([^;]+)/i.exec(disposition) ?? /filename="?([^";]+)"?/i.exec(disposition)
  const name = match ? decodeURIComponent(match[1]) : fallbackName
  const url = URL.createObjectURL(await response.blob())
  const a = document.createElement('a')
  a.href = url
  a.download = name
  a.click()
  // Hemen revoke edilirse bazı tarayıcılar (Firefox, Safari) indirmeyi başlatamadan URL'i kaybeder
  setTimeout(() => URL.revokeObjectURL(url), 0)
}
