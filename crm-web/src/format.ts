// Türkçe biçimler: 1.234.567,89 ₺ · 15.01.2027
const moneyCache = new Map<string, Intl.NumberFormat>()

export function money(value: number, currency = 'TRY', compact = false): string {
  const key = currency + compact
  let f = moneyCache.get(key)
  if (!f) {
    f = new Intl.NumberFormat('tr-TR', {
      style: 'currency',
      currency,
      maximumFractionDigits: compact ? 1 : 2,
      notation: compact ? 'compact' : 'standard',
    })
    moneyCache.set(key, f)
  }
  return f.format(value)
}

export const number = (value: number) => new Intl.NumberFormat('tr-TR').format(value)

export const percent = (value: number | null, digits = 1) =>
  value === null ? '—' : `%${new Intl.NumberFormat('tr-TR', { maximumFractionDigits: digits }).format(value)}`

export const date = (iso: string | null) => (iso ? new Date(iso).toLocaleDateString('tr-TR') : '—')

export const dateTime = (iso: string) =>
  new Date(iso).toLocaleString('tr-TR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' })

export const monthLabel = (iso: string) => new Date(iso + 'T00:00:00').toLocaleDateString('tr-TR', { month: 'short', year: '2-digit' })
