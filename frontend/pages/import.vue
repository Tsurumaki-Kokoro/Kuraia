<template>
  <div class="flat-page">
    <PageHeader
      :title="t('import.title')"
      :eyebrow="t('import.eyebrow')"
      :description="t('import.description')"
    >
      <template #actions>
        <UButton
          :label="t('import.runImport')"
          icon="i-heroicons-arrow-up-tray"
          color="primary"
          :loading="starting"
          :disabled="jobStatus === 'Running' || jobStatus === 'Pending'"
          @click="startImport"
        />
      </template>
    </PageHeader>

    <div class="grid gap-4 xl:grid-cols-[0.9fr_1.1fr]">
      <Panel
        :title="t('import.statusTitle')"
        :eyebrow="t('import.statusEyebrow')"
        :description="t('import.statusDesc')"
      >
        <div class="space-y-4">
          <div class="rounded-lg border p-4" style="border-color: var(--app-border); background: var(--app-surface-sub);">
            <p class="flat-kicker mb-2">{{ t('import.currentState') }}</p>
            <div class="flex items-center gap-2">
              <UBadge :label="jobStatusLabel" :color="statusColor" variant="soft" />
              <span class="text-sm" style="color: var(--app-muted);">
                {{ currentJob ? t('import.jobLoaded') : t('import.noActiveJob') }}
              </span>
            </div>
          </div>

          <div v-if="currentJob" class="space-y-2 text-sm" style="color: var(--app-ink-2);">
            <div class="flex items-center justify-between rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
              <span>{{ t('import.jobId') }}</span>
              <code class="font-mono text-xs" style="color: var(--app-ink);">{{ currentJob.id }}</code>
            </div>
            <div v-if="currentJob.id" class="flex items-center justify-between rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
              <span>{{ t('import.queued') }}</span>
              <span>{{ formatDate(currentJob.queuedAt) }}</span>
            </div>
            <div v-if="currentJob.startedAt" class="flex items-center justify-between rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
              <span>{{ t('import.started') }}</span>
              <span>{{ formatDate(currentJob.startedAt) }}</span>
            </div>
            <div v-if="currentJob.completedAt" class="flex items-center justify-between rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
              <span>{{ t('import.completed') }}</span>
              <span>{{ formatDate(currentJob.completedAt) }}</span>
            </div>
          </div>

          <UAlert
            v-if="currentJob?.status === 'Failed' && currentJob.error"
            :title="t('import.importFailed')"
            :description="currentJob.error"
            color="error"
            variant="soft"
          />
        </div>
      </Panel>

      <Panel
        :title="t('import.resultTitle')"
        :eyebrow="t('import.resultEyebrow')"
        :description="t('import.resultDesc')"
      >
        <div v-if="currentJob?.result" class="grid gap-3 md:grid-cols-2">
          <StatCard icon="i-heroicons-sparkles" :label="t('import.newIllustrations')" :value="currentJob.result.newIllustrations" color="green" />
          <StatCard icon="i-heroicons-document-plus" :label="t('import.newFiles')" :value="currentJob.result.newFiles" color="blue" />
          <StatCard icon="i-heroicons-arrow-path" :label="t('import.updatedFiles')" :value="currentJob.result.updatedFiles" color="amber" />
          <StatCard icon="i-heroicons-minus-circle" :label="t('import.skippedExisting')" :value="currentJob.result.skippedExisting" color="orange" />
        </div>
        <EmptyState
          v-else
          icon="i-heroicons-arrow-up-tray"
          :title="t('import.emptyTitle')"
          :description="t('import.emptyDesc')"
        />
      </Panel>
    </div>
  </div>
</template>

<script setup lang="ts">
import type { ImportJob } from '~/types/api'
import { formatDate } from '~/utils/format'

const { t } = useI18n()
const { post, get } = useApi()
const toast = useToast()
const starting = ref(false)
const currentJob = ref<ImportJob | null>(null)
let pollTimer: ReturnType<typeof setInterval> | null = null

const jobStatus = computed(() => currentJob.value?.status)
const jobStatusLabel = computed(() =>
  jobStatus.value ? t(`import.statuses.${jobStatus.value}`) : t('import.idle'),
)
const statusColor = computed(() => {
  switch (currentJob.value?.status) {
    case 'Completed':
      return 'success'
    case 'Failed':
      return 'error'
    case 'Running':
      return 'primary'
    default:
      return 'neutral'
  }
})

async function startImport() {
  starting.value = true
  try {
    const result = await post<ImportJob>('/api/import/run')
    currentJob.value = result
    startPolling(result.id)
  } catch {
    toast.add({ title: t('import.failedStartToast'), color: 'error' })
  } finally {
    starting.value = false
  }
}

function startPolling(jobId: string) {
  stopPolling()
  pollTimer = setInterval(async () => {
    try {
      const job = await get<ImportJob>(`/api/import/status/${jobId}`)
      currentJob.value = job
      if (job.status === 'Completed' || job.status === 'Failed') {
        stopPolling()
        if (job.status === 'Completed') {
          toast.add({ title: t('import.completedToast'), color: 'success' })
        }
      }
    } catch {
      stopPolling()
    }
  }, 3000)
}

function stopPolling() {
  if (pollTimer) {
    clearInterval(pollTimer)
    pollTimer = null
  }
}

onUnmounted(stopPolling)
</script>
