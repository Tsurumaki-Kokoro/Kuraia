<template>
  <div class="space-y-4">
    <Panel :title="t('settings.system.envTitle')" :eyebrow="t('settings.system.envEyebrow')" :description="t('settings.system.envDesc')">
      <template #actions>
        <UButton :label="t('common.refresh')" icon="i-heroicons-arrow-path" color="neutral" variant="ghost" size="sm" :loading="refreshing" @click="emit('refresh')" />
      </template>

      <div class="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
        <div class="surface-inset px-4 py-3">
          <p class="section-label">{{ t('settings.system.runtimeLabel') }}</p>
          <p class="mt-1 font-mono text-xs font-semibold" style="color: var(--app-ink);">{{ sys.dotNetVersion }}</p>
          <p class="mt-0.5 text-[11px]" style="color: var(--app-muted);">{{ sys.environmentName }} · v{{ sys.appVersion }}</p>
        </div>
        <div class="surface-inset px-4 py-3">
          <p class="section-label">{{ t('settings.system.osLabel') }}</p>
          <p class="mt-1 truncate font-mono text-xs font-semibold" style="color: var(--app-ink);">{{ sys.osDescription }}</p>
        </div>
        <div class="surface-inset px-4 py-3">
          <p class="section-label">{{ t('settings.system.taggerLabel') }}</p>
          <div class="mt-1 flex items-center gap-2">
            <span class="font-mono text-xs font-semibold" style="color: var(--app-ink);">{{ sys.autoTaggingProvider }}</span>
            <UBadge :label="sys.autoTaggingReady ? t('import.modelReady') : t('import.modelNotReady')" :color="sys.autoTaggingReady ? 'success' : 'warning'" variant="soft" size="xs" />
          </div>
          <p class="mt-0.5 text-[11px]" style="color: var(--app-muted);">{{ sys.autoTaggingModelVersion }} · {{ sys.autoTaggingExecutionProvider }}</p>
        </div>
      </div>

      <div class="mt-4 grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
        <div class="surface-inset px-3.5 py-2.5">
          <p class="section-label">{{ t('overview.stats.active') }}</p>
          <p class="mt-1 font-mono text-base font-semibold tabular-nums" style="color: var(--app-ink);">{{ sys.activeIllustrations.toLocaleString() }}</p>
        </div>
        <div class="surface-inset px-3.5 py-2.5">
          <p class="section-label">{{ t('overview.stats.files') }}</p>
          <p class="mt-1 font-mono text-base font-semibold tabular-nums" style="color: var(--app-ink);">{{ sys.totalFiles.toLocaleString() }}</p>
        </div>
        <div class="surface-inset px-3.5 py-2.5">
          <p class="section-label">{{ t('nav.items.tags') }}</p>
          <p class="mt-1 font-mono text-base font-semibold tabular-nums" style="color: var(--app-ink);">{{ sys.totalTags.toLocaleString() }}</p>
        </div>
        <div class="surface-inset px-3.5 py-2.5">
          <p class="section-label">{{ t('nav.items.authors') }}</p>
          <p class="mt-1 font-mono text-base font-semibold tabular-nums" style="color: var(--app-ink);">{{ sys.totalAuthors.toLocaleString() }}</p>
        </div>
        <div class="surface-inset px-3.5 py-2.5">
          <p class="section-label">{{ t('settings.system.activeJobsLabel') }}</p>
          <p class="mt-1 font-mono text-base font-semibold tabular-nums" style="color: var(--app-ink);">{{ sys.activeJobCount }}</p>
        </div>
      </div>
    </Panel>

    <Panel :title="t('settings.system.pathsTitle')" :eyebrow="t('settings.system.pathsEyebrow')">
      <div class="space-y-2 text-xs">
        <div class="surface-inset px-4 py-3">
          <p class="section-label">{{ t('settings.system.mediaRootLabel') }}</p>
          <p class="mt-1 break-all font-mono" style="color: var(--app-ink);">{{ sys.mediaRoot || '—' }}</p>
        </div>
        <div class="surface-inset px-4 py-3">
          <p class="section-label">{{ t('settings.system.dataRootLabel') }}</p>
          <p class="mt-1 break-all font-mono" style="color: var(--app-ink);">{{ sys.dataRoot || '—' }}</p>
        </div>
        <div class="surface-inset px-4 py-3">
          <p class="section-label">{{ t('settings.system.thumbnailRootLabel') }}</p>
          <p class="mt-1 break-all font-mono" style="color: var(--app-ink);">{{ sys.thumbnailRoot || '—' }}</p>
        </div>
        <div class="surface-inset px-4 py-3">
          <p class="section-label">{{ t('settings.system.glossaryDirLabel') }}</p>
          <p class="mt-1 break-all font-mono" style="color: var(--app-ink);">{{ sys.glossaryDirectory || '—' }}</p>
        </div>
      </div>
    </Panel>
  </div>
</template>

<script setup lang="ts">
import type { RuntimeSettingsDto } from '~/types/api'

const props = defineProps<{
  settings: RuntimeSettingsDto
  refreshing?: boolean
}>()

const emit = defineEmits<{
  refresh: []
}>()

const { t } = useI18n()
const sys = computed(() => props.settings.system)
</script>
