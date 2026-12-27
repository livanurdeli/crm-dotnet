import { useEffect, useState } from 'react'
import { api, ApiError } from '../api/client'
import { STAGE_LABELS, type FunnelStage, type LeaderboardEntry, type MonthlyTrend, type SalesSummary } from '../api/types'
import { MonthlyBarChart } from '../charts/MonthlyBarChart'
import { money, number, percent } from '../format'

const CURRENCIES = ['TRY', 'USD', 'EUR'] as const
const PERIODS = [{ value: 'month', label: 'Bu ay' }, { value: 'quarter', label: 'Bu çeyrek' }, { value: 'year', label: 'Bu yıl' }]

// Görebildiğin fırsatlara göre (temsilci: kendi, müdür: ekibi, admin: herkes). Veriler sunucuda 10 dk önbellekli.
export function DashboardPage() {
  const [currency, setCurrency] = useState<string>('TRY')
  const [period, setPeriod] = useState('month')
  const [summary, setSummary] = useState<SalesSummary | null>(null)
  const [funnel, setFunnel] = useState<FunnelStage[]>([])
  const [trend, setTrend] = useState<MonthlyTrend[]>([])
  const [leaders, setLeaders] = useState<LeaderboardEntry[]>([])
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    const c = `currency=${currency}`
    Promise.all([
      api<SalesSummary>(`/api/dashboard/summary?${c}`),
      api<FunnelStage[]>(`/api/dashboard/funnel?${c}`),
      api<MonthlyTrend[]>(`/api/dashboard/trend?${c}`),
    ])
      .then(([s, f, t]) => {
        setSummary(s)
        setFunnel(f)
        setTrend(t)
        setError(null)
      })
      .catch((e) => setError(e instanceof ApiError ? e.message : 'Panel yüklenemedi.'))
  }, [currency])

  useEffect(() => {
    api<LeaderboardEntry[]>(`/api/dashboard/leaderboard?currency=${currency}&period=${period}`).then(setLeaders).catch(() => setLeaders([]))
  }, [currency, period])

  const maxReached = Math.max(...funnel.map((f) => f.reached), 1)

  return (
    <section>
      <div className="page-head">
        <h1>Panel</h1>
        <div className="filters inline">
          <label className="muted">Para birimi{' '}
            <select value={currency} onChange={(e) => setCurrency(e.target.value)}>
              {CURRENCIES.map((c) => <option key={c}>{c}</option>)}
            </select>
          </label>
        </div>
      </div>
      {error && <p className="error" role="alert">{error}</p>}

      {summary && (
        <div className="tiles">
          <div className="tile hero">
            <span className="tile-label">Bu ay kazanılan</span>
            <span className="hero-value">{money(summary.wonThisMonth, currency)}</span>
            <span className="muted">
              {number(summary.wonCountThisMonth)} fırsat ·{' '}
              {summary.changePercent === null ? 'geçen ay aynı dönemde kazanç yok' : (
                <span className={summary.changePercent >= 0 ? 'delta up' : 'delta down'}>
                  {summary.changePercent >= 0 ? '▲' : '▼'} {percent(Math.abs(summary.changePercent))} geçen ayın aynı dönemine göre
                </span>
              )}
            </span>
          </div>
          <div className="tile">
            <span className="tile-label">Kazanma oranı (90 gün)</span>
            <span className="tile-value">{percent(summary.winRatePercent)}</span>
            <span className="muted">{number(summary.wonLast90Days)} kazanıldı · {number(summary.lostLast90Days)} kaybedildi</span>
          </div>
          <div className="tile">
            <span className="tile-label">Açık fırsatlar</span>
            <span className="tile-value">{money(summary.openPipelineAmount, currency, true)}</span>
            <span className="muted">{number(summary.openDealCount)} fırsat</span>
          </div>
          <div className="tile">
            <span className="tile-label">Geçen ay toplam</span>
            <span className="tile-value">{money(summary.wonLastMonth, currency, true)}</span>
            <span className="muted">Aynı döneme kadar: {money(summary.wonLastMonthToDate, currency, true)}</span>
          </div>
        </div>
      )}

      <div className="card">
        <h2>Aylık kazanılan tutar</h2>
        <MonthlyBarChart data={trend} currency={currency} />
      </div>

      <div className="grid-2">
        <div className="card">
          <h2>Satış hunisi (son 12 ay)</h2>
          <p className="muted small">Aşamaya veya ilerisine ulaşan fırsat sayısı ve bir önceki aşamadan geçiş oranı.</p>
          <ul className="funnel">
            {funnel.map((f) => (
              <li key={f.stage} title={`Şu an bu aşamada: ${number(f.currentCount)} fırsat, ${money(f.currentAmount, currency)}`}>
                <span className="funnel-label">{STAGE_LABELS[f.stage]}</span>
                <span className="funnel-track">
                  <span className="funnel-bar" style={{ width: `${(f.reached / maxReached) * 100}%` }} />
                </span>
                <span className="funnel-value">{number(f.reached)}</span>
                <span className="funnel-conv muted">{f.conversionFromPreviousPercent === null ? '' : percent(f.conversionFromPreviousPercent, 0)}</span>
              </li>
            ))}
          </ul>
        </div>
        <div className="card">
          <div className="card-head">
            <h2>Liderlik tablosu</h2>
            <select value={period} onChange={(e) => setPeriod(e.target.value)} aria-label="Dönem">
              {PERIODS.map((p) => <option key={p.value} value={p.value}>{p.label}</option>)}
            </select>
          </div>
          {leaders.length === 0 ? <p className="muted">Bu dönemde kazanılan fırsat yok.</p> : (
            <table>
              <thead><tr><th>#</th><th>Temsilci</th><th className="num">Kazanılan</th><th className="num">Adet</th><th className="num">Oran</th><th className="num">Pay</th></tr></thead>
              <tbody>
                {leaders.map((l) => (
                  <tr key={l.ownerId}>
                    <td>{l.rank}</td>
                    <td>{l.ownerName}</td>
                    <td className="num">{money(l.wonAmount, currency)}</td>
                    <td className="num">{number(l.wonCount)}</td>
                    <td className="num">{percent(l.winRatePercent, 0)}</td>
                    <td className="num">{percent(l.sharePercent, 0)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </div>
      </div>
    </section>
  )
}
