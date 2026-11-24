import { format, formatDistanceToNow } from 'date-fns'
import { enUS, ja, zhCN } from 'date-fns/locale'

export function getIntlLocale(localeCode?: string): string {
  if (localeCode === 'ja') return 'ja-JP'
  if (localeCode === 'zh-CN') return 'zh-CN'
  return 'en-US'
}

export function formatDate(dateStr: string): string {
  return format(new Date(dateStr), 'yyyy-MM-dd HH:mm')
}

export function formatDateShort(dateStr: string): string {
  return format(new Date(dateStr), 'yyyy-MM-dd')
}

export function formatRelative(dateStr: string, localeCode?: string): string {
  const locale = localeCode === 'ja' ? ja : localeCode === 'zh-CN' ? zhCN : enUS
  return formatDistanceToNow(new Date(dateStr), { addSuffix: true, locale })
}

export function formatFileSize(bytes: number): string {
  if (bytes === 0) return '0 B'
  const units = ['B', 'KB', 'MB', 'GB', 'TB']
  const i = Math.floor(Math.log(bytes) / Math.log(1024))
  const size = bytes / Math.pow(1024, i)
  return `${size.toFixed(i === 0 ? 0 : 1)} ${units[i]}`
}

export function truncateChecksum(checksum: string, length = 8): string {
  return checksum.slice(0, length) + '...'
}
