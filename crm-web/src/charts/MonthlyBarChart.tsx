import { useLayoutEffect, useRef, useState } from 'react'
import type { MonthlyTrend } from '../api/types'
import { money, monthLabel, number } from '../format'

// Aylık kazanılan tutar: tek seri → tek renk (--series-1), legend yok; eksen ve ızgara geri planda.
// Çubuklar: üstte 4px yuvarlak uç, taban düz ve eksene oturur, çubuklar arası boşluk. En yüksek ay doğrudan etiketli.
// Hover: her ayın tüm yüksekliği boyunca görünmez bir hedef → tooltip. "Tablo" ile aynı veri tablo olarak (erişilebilirlik).
// Grafik kapsayıcının GERÇEK piksel genişliğinde çizilir (viewBox ile ölçeklemek yazıları da büyütürdü).
const H = 260
const M = { top: 24, right: 12, bottom: 28, left: 64 }

export function MonthlyBarChart({ data, currency }: { data: MonthlyTrend[]; currency: string }) {
  const [hover, setHover] = useState<number | null>(null)
  const [asTable, setAsTable] = useState(false)
  const areaRef = useRef<HTMLDivElement>(null)
  const [W, setW] = useState(720)

  useLayoutEffect(() => {
    const el = areaRef.current
    if (!el) return
    const observer = new ResizeObserver(([entry]) => setW(Math.max(320, Math.round(entry.contentRect.width))))
    observer.observe(el)
    return () => observer.disconnect()
  }, [asTable])

  if (data.length === 0) return <p className="muted">Bu dönemde kazanılan fırsat yok.</p>

  const max = Math.max(...data.map((d) => d.wonAmount), 1)
  const ticks = niceTicks(max)
  const top = ticks[ticks.length - 1]
  const innerW = W - M.left - M.right
  const innerH = H - M.top - M.bottom
  const band = innerW / data.length
  const barW = Math.max(4, Math.min(48, band - 8))
  const x = (i: number) => M.left + i * band + (band - barW) / 2
  const y = (v: number) => M.top + innerH - (v / top) * innerH
  const maxIndex = data.findIndex((d) => d.wonAmount === max)

  return (
    <div className="chart">
      <div className="chart-tools">
        <button className="link-button" onClick={() => setAsTable((t) => !t)} aria-pressed={asTable}>
          {asTable ? 'Grafik' : 'Tablo'}
        </button>
      </div>
      {asTable ? (
        <table>
          <thead><tr><th>Ay</th><th className="num">Kazanılan</th><th className="num">Adet</th><th className="num">Önceki aya göre</th><th className="num">Kümülatif</th></tr></thead>
          <tbody>
            {data.map((d) => (
              <tr key={d.month}>
                <td>{monthLabel(d.month)}</td>
                <td className="num">{money(d.wonAmount, currency)}</td>
                <td className="num">{number(d.wonCount)}</td>
                <td className="num">{d.changeFromPrevious === null ? '—' : money(d.changeFromPrevious, currency)}</td>
                <td className="num">{money(d.runningTotal, currency)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      ) : (
        <div className="chart-area" ref={areaRef}>
          <svg width={W} height={H} viewBox={`0 0 ${W} ${H}`} role="img" aria-label={`Aylık kazanılan tutar, ${data.length} ay`}>
            {ticks.map((t) => (
              <g key={t}>
                <line x1={M.left} x2={W - M.right} y1={y(t)} y2={y(t)} className="grid" />
                <text x={M.left - 8} y={y(t)} className="tick" textAnchor="end" dominantBaseline="middle">{money(t, currency, true)}</text>
              </g>
            ))}
            {data.map((d, i) => {
              const h = Math.max(0, M.top + innerH - y(d.wonAmount))
              return (
                <g key={d.month}>
                  {h > 0 && <path d={roundedTopBar(x(i), y(d.wonAmount), barW, h, 4)} className={`bar ${hover === i ? 'active' : ''}`} />}
                  {i === maxIndex && h > 0 && (
                    <text x={x(i) + barW / 2} y={y(d.wonAmount) - 6} className="direct-label" textAnchor="middle">{money(d.wonAmount, currency, true)}</text>
                  )}
                  {(data.length <= 12 || i % 2 === 0) && (
                    <text x={x(i) + barW / 2} y={H - 8} className="tick" textAnchor="middle">{monthLabel(d.month)}</text>
                  )}
                  <rect x={M.left + i * band} y={M.top} width={band} height={innerH} fill="transparent"
                    onMouseEnter={() => setHover(i)} onMouseLeave={() => setHover(null)} />
                </g>
              )
            })}
            <line x1={M.left} x2={W - M.right} y1={M.top + innerH} y2={M.top + innerH} className="axis" />
          </svg>
          {hover !== null && (
            <div className="tooltip" style={{ left: `${((x(hover) + barW / 2) / W) * 100}%`, top: `${(Math.min(y(data[hover].wonAmount), M.top + innerH - 40) / H) * 100}%` }}>
              <strong>{monthLabel(data[hover].month)}</strong>
              <span>{money(data[hover].wonAmount, currency)}</span>
              <span className="muted">{number(data[hover].wonCount)} fırsat</span>
            </div>
          )}
        </div>
      )}
    </div>
  )
}

// Üst köşeleri yuvarlak, tabanı düz çubuk (veri ucu yuvarlanır, eksene oturan taraf değil)
function roundedTopBar(x: number, y: number, w: number, h: number, r: number): string {
  const rr = Math.min(r, w / 2, h)
  return `M${x},${y + h} V${y + rr} Q${x},${y} ${x + rr},${y} H${x + w - rr} Q${x + w},${y} ${x + w},${y + rr} V${y + h} Z`
}

// 0'dan başlayan, "yuvarlak" adımlı 4-5 tik (1, 2, 2.5, 5 × 10^n)
function niceTicks(max: number): number[] {
  const rough = max / 4
  const pow = 10 ** Math.floor(Math.log10(rough))
  const step = [1, 2, 2.5, 5, 10].map((m) => m * pow).find((s) => s >= rough) ?? rough
  const ticks: number[] = []
  for (let t = 0; t <= max + step * 0.999; t += step) ticks.push(t)
  return ticks
}
