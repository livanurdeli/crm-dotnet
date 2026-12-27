import { useEffect, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { api, ApiError, download } from '../api/client'
import type { CompanyListItem, PagedResult } from '../api/types'
import { date, number } from '../format'

const SORTS = [
  { value: 'name', label: 'Ada göre (A→Z)' },
  { value: '-name', label: 'Ada göre (Z→A)' },
  { value: '-createdAt', label: 'En yeni' },
  { value: 'createdAt', label: 'En eski' },
  { value: 'industry', label: 'Sektöre göre' },
]
const PAGE_SIZE = 20

// Filtreler URL'de (?search=&industry=&sort=&page=): sayfa yenilenince, geri tuşunda ve paylaşılan linkte aynı liste.
export function CompaniesPage() {
  const [params, setParams] = useSearchParams()
  const search = params.get('search') ?? ''
  const industry = params.get('industry') ?? ''
  const sort = params.get('sort') ?? 'name'
  const page = Number(params.get('page') ?? '1')

  const [searchInput, setSearchInput] = useState(search)
  // Yanıtı hangi sorgu için aldığımızı da saklıyoruz: "yükleniyor" = elimizdeki yanıt şimdiki sorgunun değil
  const [result, setResult] = useState<{ key: string; data: PagedResult<CompanyListItem> } | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [exporting, setExporting] = useState(false)

  const update = (changes: Record<string, string>) => {
    const next = new URLSearchParams(params)
    for (const [k, v] of Object.entries(changes)) {
      if (v) next.set(k, v)
      else next.delete(k)
    }
    if (!('page' in changes)) next.delete('page') // Filtre değişince 1. sayfaya dön
    setParams(next)
  }

  // Arama kutusu: her tuşta istek değil, yazmayı bırakınca (300 ms) — "debounce"
  useEffect(() => {
    const t = setTimeout(() => searchInput !== search && update({ search: searchInput.trim() }), 300)
    return () => clearTimeout(t)
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [searchInput])

  const query = new URLSearchParams({ sort, page: String(page), pageSize: String(PAGE_SIZE) })
  if (search) query.set('search', search)
  if (industry) query.set('industry', industry)
  const key = query.toString()
  const data = result?.data ?? null
  const loading = result?.key !== key

  useEffect(() => {
    const controller = new AbortController() // Hızlı filtre değişiminde eski yanıt yenisinin üzerine yazmasın
    api<PagedResult<CompanyListItem>>(`/api/companies?${key}`, { signal: controller.signal })
      .then((d) => {
        setResult({ key, data: d })
        setError(null)
      })
      .catch((e) => {
        if (!controller.signal.aborted) setError(e instanceof ApiError ? e.message : 'Liste yüklenemedi.')
      })
    return () => controller.abort()
  }, [key])

  async function exportExcel() {
    const query = new URLSearchParams({ sort })
    if (search) query.set('search', search)
    if (industry) query.set('industry', industry)
    setExporting(true)
    try {
      await download(`/api/companies/export?${query}`, 'firmalar.xlsx')
    } catch (e) {
      setError(e instanceof ApiError ? e.message : 'Dışa aktarılamadı.')
    } finally {
      setExporting(false)
    }
  }

  return (
    <section>
      <div className="page-head">
        <h1>Firmalar</h1>
        <button className="button" onClick={() => void exportExcel()} disabled={exporting}>
          {exporting ? 'Hazırlanıyor…' : 'Excel’e aktar'}
        </button>
      </div>

      <div className="filters">
        <input type="search" placeholder="Ad veya vergi no ara…" value={searchInput} onChange={(e) => setSearchInput(e.target.value)} aria-label="Ara" />
        <input placeholder="Sektör (tam ad)" defaultValue={industry} onKeyDown={(e) => e.key === 'Enter' && update({ industry: e.currentTarget.value.trim() })}
          onBlur={(e) => e.currentTarget.value.trim() !== industry && update({ industry: e.currentTarget.value.trim() })} aria-label="Sektör" />
        <select value={sort} onChange={(e) => update({ sort: e.target.value })} aria-label="Sıralama">
          {SORTS.map((s) => (
            <option key={s.value} value={s.value}>{s.label}</option>
          ))}
        </select>
        {data && <span className="muted">{number(data.totalCount)} firma</span>}
      </div>

      {error && <p className="error" role="alert">{error}</p>}

      <div className={`table-wrap ${loading ? 'loading' : ''}`}>
        <table>
          <thead>
            <tr>
              <th>Firma</th>
              <th>Sektör</th>
              <th>Telefon</th>
              <th className="num">Kişi</th>
              <th className="num">Açık fırsat</th>
              <th>Oluşturulma</th>
            </tr>
          </thead>
          <tbody>
            {data?.items.map((c) => (
              <tr key={c.id}>
                <td><Link to={`/companies/${c.id}`}>{c.name}</Link></td>
                <td>{c.industry ?? '—'}</td>
                <td>{c.phone ?? '—'}</td>
                <td className="num">{c.contactCount}</td>
                <td className="num">{c.openDealCount}</td>
                <td>{date(c.createdAt)}</td>
              </tr>
            ))}
            {data && data.items.length === 0 && (
              <tr><td colSpan={6} className="muted center">Sonuç yok.</td></tr>
            )}
          </tbody>
        </table>
      </div>

      {data && data.totalPages > 1 && (
        <nav className="pager" aria-label="Sayfalar">
          <button className="button" disabled={!data.hasPreviousPage} onClick={() => update({ page: String(page - 1) })}>‹ Önceki</button>
          <span>Sayfa {number(page)} / {number(data.totalPages)}</span>
          <button className="button" disabled={!data.hasNextPage} onClick={() => update({ page: String(page + 1) })}>Sonraki ›</button>
        </nav>
      )}
    </section>
  )
}
