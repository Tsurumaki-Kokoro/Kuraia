import { buildQuery } from '~/utils/query'

export function useApi() {
  const toast = useToast()
  const { $i18n } = useNuxtApp()
  const t = (key: string) => ($i18n as { t: (k: string) => string }).t(key)

  async function handleError(err: any): Promise<never> {
    if (err.status === 409) {
      toast.add({
        title: t('api.conflict'),
        description: err.data?.error ?? t('api.duplicateEntry'),
        color: 'warning',
      })
    } else if (err.status === 404) {
      toast.add({ title: t('api.notFound'), color: 'warning' })
    } else if (err.status === 400) {
      toast.add({
        title: t('api.badRequest'),
        description: err.data?.error ?? t('api.invalidRequest'),
        color: 'warning',
      })
    } else {
      toast.add({
        title: t('api.error'),
        description: err.message ?? t('api.unexpectedError'),
        color: 'error',
      })
    }
    throw err
  }

  async function get<T>(url: string, params?: Record<string, unknown>): Promise<T> {
    const fullUrl = params ? `${url}${buildQuery(params)}` : url
    return $fetch<T>(fullUrl, { method: 'GET' }).catch(handleError)
  }

  async function post<T>(url: string, body?: Record<string, any> | BodyInit | null): Promise<T> {
    return $fetch<T>(url, { method: 'POST', body }).catch(handleError)
  }

  async function put<T>(url: string, body?: Record<string, any> | BodyInit | null): Promise<T> {
    return $fetch<T>(url, { method: 'PUT', body }).catch(handleError)
  }

  async function del<T = void>(url: string): Promise<T> {
    return $fetch<T>(url, { method: 'DELETE' }).catch(handleError)
  }

  return { get, post, put, del }
}
