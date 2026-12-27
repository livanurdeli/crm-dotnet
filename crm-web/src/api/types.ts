// API'nin döndürdüğü JSON'un TypeScript karşılıkları (C# record'ları ile birebir; enum'lar metin olarak gelir).

export type Role = 'Admin' | 'SalesManager' | 'SalesRep'

export interface User {
  id: number
  email: string
  firstName: string
  lastName: string
  role: Role
  managerId: number | null
}

export interface AuthResponse {
  accessToken: string
  accessTokenExpiresAt: string
  refreshToken: string
  refreshTokenExpiresAt: string
  user: User
}

export interface PagedResult<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
  hasNextPage: boolean // API'deki PagedResult ile aynı ad (önceden hasNext/hasPrevious yazılıydı → sayfalama butonları hep pasifti)
  hasPreviousPage: boolean
}

export interface CompanyListItem {
  id: number
  name: string
  industry: string | null
  phone: string | null
  ownerId: number
  contactCount: number
  openDealCount: number
  createdAt: string
}

export const STAGES = ['New', 'Meeting', 'Proposal', 'Negotiation', 'Won', 'Lost'] as const
export type DealStage = (typeof STAGES)[number]

export const STAGE_LABELS: Record<DealStage, string> = {
  New: 'Yeni',
  Meeting: 'Görüşme',
  Proposal: 'Teklif',
  Negotiation: 'Pazarlık',
  Won: 'Kazanıldı',
  Lost: 'Kaybedildi',
}

export interface CompanyDetail {
  id: number
  name: string
  industry: string | null
  taxNumber: string | null
  phone: string | null
  address: string | null
  ownerId: number
  createdAt: string
  contacts: { id: number; fullName: string; title: string | null; email: string | null; phone: string | null }[]
  openDeals: { id: number; title: string; amount: number; currency: string; stage: DealStage; expectedCloseDate: string | null; ownerId: number }[]
}

export interface DealCard {
  id: number
  title: string
  amount: number
  currency: string
  companyName: string
  ownerId: number
  expectedCloseDate: string | null
  version: number
}

export interface DealBoard {
  columns: { stage: DealStage; count: number; totals: { currency: string; amount: number }[]; deals: DealCard[] }[]
}

export interface SalesSummary {
  currency: string
  wonThisMonth: number
  wonCountThisMonth: number
  wonLastMonthToDate: number
  wonLastMonth: number
  changePercent: number | null
  winRatePercent: number | null
  wonLast90Days: number
  lostLast90Days: number
  openDealCount: number
  openPipelineAmount: number
}

export interface FunnelStage {
  stage: DealStage
  reached: number
  conversionFromPreviousPercent: number | null
  currentCount: number
  currentAmount: number
}

export interface LeaderboardEntry {
  rank: number
  ownerId: number
  ownerName: string
  wonAmount: number
  wonCount: number
  lostCount: number
  winRatePercent: number | null
  sharePercent: number
}

export interface MonthlyTrend {
  month: string
  wonAmount: number
  wonCount: number
  changeFromPrevious: number | null
  runningTotal: number
}

export interface AppNotification {
  id: number
  type: string
  title: string
  message: string
  link: string | null
  isRead: boolean
  createdAt: string
}
