import { useCallback, useEffect, useState, type DragEvent } from 'react'
import { api, ApiError, jsonBody } from '../api/client'
import { STAGE_LABELS, type DealBoard, type DealCard, type DealStage } from '../api/types'
import { date, money } from '../format'

// Satış hunisi Kanban'ı. Kart sürüklenip başka sütuna bırakılınca PATCH /api/deals/{id}/stage.
// - İyimser güncelleme: kart HEMEN taşınır (kullanıcı beklemez), sunucu reddederse eski yerine döner.
// - Kurallar sunucuda (Deal.ChangeStage): Kazanıldı son durum, Kaybedildi için sebep zorunlu. Arayüz sadece kolaylaştırır.
// - version: kartı okuduğumuz sürüm. Başkası bu arada değiştirdiyse 409 → tahtayı yeniden yükle.
// - Klavye erişimi: sürükle-bırak fareye özgü; her kartta "Taşı" menüsü aynı işi klavyeyle yapar.
export function BoardPage() {
  const [board, setBoard] = useState<DealBoard | null>(null)
  const [message, setMessage] = useState<{ kind: 'error' | 'info'; text: string } | null>(null)
  const [dragOver, setDragOver] = useState<DealStage | null>(null)
  const [pending, setPending] = useState<number | null>(null)

  const load = useCallback(() => api<DealBoard>('/api/deals/board?cardLimit=30').then(setBoard), [])
  useEffect(() => {
    load().catch(() => setMessage({ kind: 'error', text: 'Tahta yüklenemedi.' }))
  }, [load])

  async function move(card: DealCard, from: DealStage, to: DealStage) {
    if (from === to || pending !== null || !board) return
    let lostReason: string | null = null
    if (to === 'Lost') {
      lostReason = window.prompt(`"${card.title}" neden kaybedildi?`)?.trim() || null
      if (!lostReason) return // Vazgeçti
    }

    const before = board
    setBoard(moveCard(board, card.id, from, to)) // İyimser: hemen taşı
    setPending(card.id)
    setMessage(null)
    try {
      const updated = await api<{ version: number }>(`/api/deals/${card.id}/stage`, jsonBody('PATCH', { stage: to, lostReason, version: card.version }))
      // Yeni sürümü karta yaz (bir sonraki taşıma için) ve sütun toplamları için tahtayı tazele
      setBoard((b) => (b ? withVersion(b, card.id, updated.version) : b))
      void load()
      if (to === 'Won') setMessage({ kind: 'info', text: `"${card.title}" kazanıldı 🎉` })
    } catch (e) {
      setBoard(before) // Geri al
      if (e instanceof ApiError && e.status === 409) {
        setMessage({ kind: 'error', text: 'Bu fırsat bu arada başka biri tarafından değiştirilmiş; tahta yenilendi.' })
        void load()
      } else {
        setMessage({ kind: 'error', text: e instanceof ApiError ? e.message : 'Aşama değiştirilemedi.' })
      }
    } finally {
      setPending(null)
    }
  }

  function onDrop(e: DragEvent, to: DealStage) {
    e.preventDefault()
    setDragOver(null)
    const data = e.dataTransfer.getData('application/x-deal')
    if (!data || !board) return
    const { id, from } = JSON.parse(data) as { id: number; from: DealStage }
    const card = board.columns.find((c) => c.stage === from)?.deals.find((d) => d.id === id)
    if (card) void move(card, from, to)
  }

  if (!board) return message ? <p className="error">{message.text}</p> : <p className="muted">Yükleniyor…</p>

  return (
    <section>
      <div className="page-head">
        <h1>Satış Hunisi</h1>
        <span className="muted">Kartı sürükleyip başka bir aşamaya bırakın. Kapanan fırsatlar son 30 gün.</span>
      </div>
      {message && <p className={message.kind === 'error' ? 'error' : 'info'} role="status">{message.text}</p>}
      <div className="board">
        {board.columns.map((col) => (
          <div
            key={col.stage}
            className={`column ${dragOver === col.stage ? 'drag-over' : ''}`}
            onDragOver={(e) => {
              e.preventDefault()
              e.dataTransfer.dropEffect = 'move'
              setDragOver(col.stage)
            }}
            onDragLeave={() => setDragOver((s) => (s === col.stage ? null : s))}
            onDrop={(e) => onDrop(e, col.stage)}
          >
            <header>
              <span className={`stage stage-${col.stage}`}>{STAGE_LABELS[col.stage]}</span>
              <span className="count">{col.count}</span>
            </header>
            <div className="totals">{col.totals.map((t) => money(t.amount, t.currency, true)).join(' · ') || '—'}</div>
            <div className="cards">
              {col.deals.map((d) => (
                <article
                  key={d.id}
                  className={`deal-card ${pending === d.id ? 'pending' : ''}`}
                  draggable={col.stage !== 'Won' && pending === null}
                  onDragStart={(e) => {
                    e.dataTransfer.setData('application/x-deal', JSON.stringify({ id: d.id, from: col.stage }))
                    e.dataTransfer.effectAllowed = 'move'
                  }}
                >
                  <strong>{d.title}</strong>
                  <span className="muted">{d.companyName}</span>
                  <span className="amount">{money(d.amount, d.currency)}</span>
                  <span className="muted small">Kapanış: {date(d.expectedCloseDate)}</span>
                  {col.stage !== 'Won' && (
                    <select
                      className="move-select"
                      aria-label={`${d.title} fırsatını taşı`}
                      value=""
                      disabled={pending !== null}
                      onChange={(e) => void move(d, col.stage, e.target.value as DealStage)}
                    >
                      <option value="">Taşı…</option>
                      {board.columns.filter((c) => c.stage !== col.stage).map((c) => (
                        <option key={c.stage} value={c.stage}>{STAGE_LABELS[c.stage]}</option>
                      ))}
                    </select>
                  )}
                </article>
              ))}
              {col.count > col.deals.length && <p className="muted small center">+{col.count - col.deals.length} fırsat daha</p>}
            </div>
          </div>
        ))}
      </div>
    </section>
  )
}

function moveCard(board: DealBoard, id: number, from: DealStage, to: DealStage): DealBoard {
  const card = board.columns.find((c) => c.stage === from)?.deals.find((d) => d.id === id)
  if (!card) return board
  return {
    columns: board.columns.map((c) =>
      c.stage === from ? { ...c, count: c.count - 1, deals: c.deals.filter((d) => d.id !== id) }
      : c.stage === to ? { ...c, count: c.count + 1, deals: [card, ...c.deals] }
      : c,
    ),
  }
}

function withVersion(board: DealBoard, id: number, version: number): DealBoard {
  return { columns: board.columns.map((c) => ({ ...c, deals: c.deals.map((d) => (d.id === id ? { ...d, version } : d)) })) }
}
