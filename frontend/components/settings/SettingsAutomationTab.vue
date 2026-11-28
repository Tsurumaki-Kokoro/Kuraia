<template>
  <div class="space-y-4">
    <Panel :title="t('settings.automation.rootsTitle')" :eyebrow="t('settings.automation.rootsEyebrow')" :description="t('settings.automation.rootsDesc')">
      <template #actions>
        <div class="flex items-center gap-2">
          <UButton :label="t('settings.resetSectionBtn')" color="neutral" variant="outline" size="sm" :loading="saving" @click="resetRoots" />
          <UButton :label="t('common.save')" icon="i-heroicons-check" color="primary" size="sm" :loading="saving" @click="saveAll" />
        </div>
      </template>

      <div v-if="!rootForms.length" class="text-sm" style="color: var(--app-muted);">
        {{ t('settings.automation.noRoots') }}
      </div>
      <div v-else class="space-y-2.5">
        <div
          v-for="root in rootForms"
          :key="root.name"
          class="flex flex-col gap-3 rounded-lg border px-4 py-3 md:flex-row md:items-center md:justify-between"
          style="border-color: var(--app-border); background: var(--app-surface-sub);"
        >
          <div class="min-w-0">
            <div class="flex flex-wrap items-center gap-2">
              <span class="text-sm font-semibold" style="color: var(--app-ink);">{{ root.name }}</span>
              <UBadge :label="root.isOnline ? t('storage.online') : t('storage.offline')" :color="root.isOnline ? 'success' : 'error'" variant="soft" size="xs" />
              <UBadge v-if="root.isReadOnly" :label="t('storage.readOnly')" color="neutral" variant="outline" size="xs" />
            </div>
            <p class="mt-0.5 truncate font-mono text-xs" style="color: var(--app-muted);">{{ root.rootDirectory }}</p>
          </div>

          <div class="flex flex-wrap items-center gap-4 text-xs" style="color: var(--app-ink-2);">
            <label class="flex cursor-pointer items-center gap-2">
              <input v-model="root.autoTagOnImport" type="checkbox" class="rounded">
              <span>{{ t('storage.autoTagOnImport') }}</span>
            </label>
            <label class="flex cursor-pointer items-center gap-2">
              <input v-model="root.autoPixivSyncOnImport" type="checkbox" class="rounded">
              <span>{{ t('storage.autoPixivSyncOnImport') }}</span>
            </label>
          </div>
        </div>
      </div>
    </Panel>

    <Panel :title="t('settings.automation.scheduleTitle')" :eyebrow="t('settings.automation.scheduleEyebrow')" :description="t('settings.automation.scheduleDesc')">
      <template #actions>
        <div class="flex items-center gap-2">
          <UButton :label="t('settings.resetSectionBtn')" color="neutral" variant="outline" size="sm" :loading="saving" @click="resetSchedule" />
          <UButton :label="t('common.save')" icon="i-heroicons-check" color="primary" size="sm" :loading="saving" @click="saveAll" />
        </div>
      </template>

      <div class="space-y-4">
        <label class="flex cursor-pointer items-center justify-between gap-3 rounded-lg border px-4 py-3 text-sm" style="border-color: var(--app-border); background: var(--app-surface-sub);">
          <div>
            <p class="font-medium" style="color: var(--app-ink);">{{ t('settings.automation.autoImportEnabledLabel') }}</p>
            <p class="text-xs" style="color: var(--app-muted);">{{ t('settings.automation.autoImportEnabledHint') }}</p>
          </div>
          <input v-model="automationForm.autoImportEnabled" type="checkbox" class="rounded">
        </label>

        <div class="grid gap-4 md:grid-cols-2">
          <UFormField :label="t('settings.automation.intervalLabel')">
            <UInput v-model.number="automationForm.importIntervalMinutes" type="number" min="1" max="1440" />
          </UFormField>
          <UFormField :label="t('settings.automation.initialDelayLabel')">
            <UInput v-model.number="automationForm.initialDelaySeconds" type="number" min="5" max="3600" />
          </UFormField>
        </div>
      </div>
    </Panel>
  </div>
</template>

<script setup lang="ts">
import type { AutomationSettingsDto, RuntimeSettingsDto, StorageRootAutomationSettingDto } from '~/types/api'

const props = defineProps<{
  settings: RuntimeSettingsDto
}>()

const emit = defineEmits<{
  updated: [next: RuntimeSettingsDto]
}>()

const { t } = useI18n()
const { put, post } = useApi()
const toast = useToast()

const saving = ref(false)
const automationForm = reactive<AutomationSettingsDto>({ ...props.settings.automation })
const rootForms = ref<StorageRootAutomationSettingDto[]>(props.settings.storageRoots.map(r => ({ ...r })))

watch(() => props.settings, (next) => {
  Object.assign(automationForm, next.automation)
  rootForms.value = next.storageRoots.map(r => ({ ...r }))
}, { deep: true })

async function saveAll() {
  saving.value = true
  try {
    const updated = await put<RuntimeSettingsDto>('/api/settings', {
      automation: {
        autoImportEnabled: automationForm.autoImportEnabled,
        importIntervalMinutes: Number(automationForm.importIntervalMinutes) || 30,
        initialDelaySeconds: Number(automationForm.initialDelaySeconds) || 30,
      },
      storageRoots: rootForms.value.map(r => ({
        name: r.name,
        autoTagOnImport: r.autoTagOnImport,
        autoPixivSyncOnImport: r.autoPixivSyncOnImport,
      })),
    })
    emit('updated', updated)
    toast.add({ title: t('settings.savedToast'), color: 'success' })
  } finally {
    saving.value = false
  }
}

async function resetRoots() {
  saving.value = true
  try {
    const updated = await post<RuntimeSettingsDto>('/api/settings/reset', { section: 'storage-roots' })
    emit('updated', updated)
    toast.add({ title: t('settings.resetToast'), color: 'success' })
  } finally {
    saving.value = false
  }
}

async function resetSchedule() {
  saving.value = true
  try {
    const updated = await post<RuntimeSettingsDto>('/api/settings/reset', { section: 'automation' })
    emit('updated', updated)
    toast.add({ title: t('settings.resetToast'), color: 'success' })
  } finally {
    saving.value = false
  }
}
</script>
