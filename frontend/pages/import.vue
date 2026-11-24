<template>
  <div class="flat-page">
    <PageHeader
      title="Import Workspace"
      eyebrow="Operations"
      description="Scan configured storage roots, index new illustrations, and monitor the live import job without leaving the page."
    >
      <template #actions>
        <UButton
          label="Run import"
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
        title="Import status"
        eyebrow="Live"
        description="The queue is in-memory, so this page is the primary place to monitor the current run."
      >
        <div class="space-y-4">
          <div class="rounded-lg border p-4" style="border-color: var(--app-border); background: var(--app-surface-sub);">
            <p class="flat-kicker mb-2">Current state</p>
            <div class="flex items-center gap-2">
              <UBadge :label="jobStatus || 'Idle'" :color="statusColor" variant="soft" />
              <span class="text-sm" style="color: var(--app-muted);">
                {{ currentJob ? 'Job loaded' : 'No active job yet' }}
              </span>
            </div>
          </div>

          <div v-if="currentJob" class="space-y-2 text-sm" style="color: var(--app-ink-2);">
            <div class="flex items-center justify-between rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
              <span>Job ID</span>
              <code class="font-mono text-xs" style="color: var(--app-ink);">{{ currentJob.id }}</code>
            </div>
            <div v-if="currentJob.id" class="flex items-center justify-between rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
              <span>Queued</span>
              <span>{{ formatDate(currentJob.queuedAt) }}</span>
            </div>
            <div v-if="currentJob.startedAt" class="flex items-center justify-between rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
              <span>Started</span>
              <span>{{ formatDate(currentJob.startedAt) }}</span>
            </div>
            <div v-if="currentJob.completedAt" class="flex items-center justify-between rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
              <span>Completed</span>
              <span>{{ formatDate(currentJob.completedAt) }}</span>
            </div>
          </div>

          <UAlert
            v-if="currentJob?.status === 'Failed' && currentJob.error"
            title="Import failed"
            :description="currentJob.error"
            color="error"
            variant="soft"
          />
        </div>
      </Panel>

      <Panel
        title="Import result"
        eyebrow="Outcome"
        description="A concise breakdown of what the last successful import changed."
      >
        <div v-if="currentJob?.result" class="grid gap-3 md:grid-cols-2">
          <StatCard icon="i-heroicons-sparkles" label="New illustrations" :value="currentJob.result.newIllustrations" color="green" />
          <StatCard icon="i-heroicons-document-plus" label="New files" :value="currentJob.result.newFiles" color="blue" />
          <StatCard icon="i-heroicons-arrow-path" label="Updated files" :value="currentJob.result.updatedFiles" color="amber" />
          <StatCard icon="i-heroicons-minus-circle" label="Skipped existing" :value="currentJob.result.skippedExisting" color="orange" />
        </div>
        <EmptyState
          v-else
          icon="i-heroicons-arrow-up-tray"
          title="No completed import yet"
          description="Run an import to see a result summary with newly indexed files and duplicate skips."
        />
      </Panel>
    </div>
  </div>
</template>

<script setup lang="ts">
import type { ImportJob } from '~/types/api'
import { formatDate } from '~/utils/format'

const { post, get } = useApi()
const toast = useToast()
const starting = ref(false)
const currentJob = ref<ImportJob | null>(null)
let pollTimer: ReturnType<typeof setInterval> | null = null

const jobStatus = computed(() => currentJob.value?.status)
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
    toast.add({ title: 'Failed to start import', color: 'error' })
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
          toast.add({ title: 'Import completed', color: 'success' })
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
