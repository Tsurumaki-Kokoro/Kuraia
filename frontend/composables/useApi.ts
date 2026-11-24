import { buildQuery } from '~/utils/query'

export function useApi() {
  const toast = useToast()

  async function handleError(err: any): Promise<never> {
    if (err.status === 409) {
      toast.add({
        title: 'Conflict',
        description: err.data?.error ?? 'Duplicate entry',
        color: 'warning',
      })
    } else if (err.status === 404) {
      toast.add({ title: 'Not Found', color: 'warning' })
    } else if (err.status === 400) {
      toast.add({
        title: 'Bad Request',
        description: err.data?.error ?? 'Invalid request',
        color: 'warning',
      })
    } else {
      toast.add({
        title: 'Error',
        description: err.message ?? 'An unexpected error occurred',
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

  async function del(url: string): Promise<void> {
    return $fetch<void>(url, { method: 'DELETE' }).catch(handleError)
  }

  return { get, post, put, del }
}
