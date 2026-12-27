import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { api, ApiError } from '../api/client'
import { STAGE_LABELS, type CompanyDetail } from '../api/types'
import { date, money } from '../format'

export function CompanyDetailPage() {
  const { id } = useParams()
  const [company, setCompany] = useState<CompanyDetail | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    api<CompanyDetail>(`/api/companies/${id}`)
      .then(setCompany)
      .catch((e) =>
        setError(e instanceof ApiError && e.status === 403 ? 'Bu firmayı görme yetkiniz yok.' : e instanceof ApiError && e.status === 404 ? 'Firma bulunamadı.' : 'Yüklenemedi.'),
      )
  }, [id])

  if (error) return <p className="error" role="alert">{error} <Link to="/companies">Listeye dön</Link></p>
  if (!company) return <p className="muted">Yükleniyor…</p>

  return (
    <section>
      <p><Link to="/companies">‹ Firmalar</Link></p>
      <div className="page-head"><h1>{company.name}</h1></div>
      <div className="grid-2">
        <div className="card">
          <h2>Bilgiler</h2>
          <dl className="facts">
            <dt>Sektör</dt><dd>{company.industry ?? '—'}</dd>
            <dt>Vergi no</dt><dd>{company.taxNumber ?? '—'}</dd>
            <dt>Telefon</dt><dd>{company.phone ?? '—'}</dd>
            <dt>Adres</dt><dd>{company.address ?? '—'}</dd>
            <dt>Oluşturulma</dt><dd>{date(company.createdAt)}</dd>
          </dl>
        </div>
        <div className="card">
          <h2>Kişiler ({company.contacts.length})</h2>
          {company.contacts.length === 0 ? <p className="muted">Kişi yok.</p> : (
            <ul className="plain-list">
              {company.contacts.map((c) => (
                <li key={c.id}>
                  <strong>{c.fullName}</strong>{c.title && <span className="muted"> · {c.title}</span>}
                  <br /><small className="muted">{[c.email, c.phone].filter(Boolean).join(' · ') || '—'}</small>
                </li>
              ))}
            </ul>
          )}
        </div>
      </div>
      <div className="card">
        <h2>Açık fırsatlar ({company.openDeals.length})</h2>
        {company.openDeals.length === 0 ? <p className="muted">Açık fırsat yok.</p> : (
          <table>
            <thead><tr><th>Fırsat</th><th>Aşama</th><th className="num">Tutar</th><th>Beklenen kapanış</th></tr></thead>
            <tbody>
              {company.openDeals.map((d) => (
                <tr key={d.id}>
                  <td>{d.title}</td>
                  <td><span className={`stage stage-${d.stage}`}>{STAGE_LABELS[d.stage]}</span></td>
                  <td className="num">{money(d.amount, d.currency)}</td>
                  <td>{date(d.expectedCloseDate)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>
    </section>
  )
}
