import type { BackgroundJobDto } from '~/types/api'

export function useActiveJobs() {
  const activeJobs = useState<BackgroundJobDto[]>('active-jobs', () => [])
  const pollingStarted = useState<boolean>('active-jobs-polling-started', () => false)
  let timer: ReturnType<typeof setTimeout> | undefined

  const hasActiveJobs = computed(() => activeJobs.value.length > 0)

  async function refreshActiveJobs() {
    try {
      activeJobs.value = await $fetch<BackgroundJobDto[]>('/api/jobs/active')
    } catch {
      // Silent background poll failure
    }
  }

  function scheduleNextPoll() {
    if (!import.meta.client) return
    if (timer) clearTimeout(timer)
    const interval = activeJobs.value.length > 0 ? 3000 : 15000
    timer = setTimeout(async () => {
      await refreshActiveJobs()
      scheduleNextPoll()
    }, interval)
  }

  function startGlobalPolling() {
    if (!import.meta.client || pollingStarted.value) return
    pollingStarted.value = true
    void refreshActiveJobs().then(scheduleNextPoll)
  }

  function stopGlobalPolling() {
    if (timer) {
      clearTimeout(timer)
      timer = undefined
    }
    pollingStarted.value = false
  }

  return {
    activeJobs,
    hasActiveJobs,
    refreshActiveJobs,
    startGlobalPolling,
    stopGlobalPolling,
  }
}
