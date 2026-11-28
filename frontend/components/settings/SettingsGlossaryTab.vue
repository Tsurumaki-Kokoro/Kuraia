<template>
  <div class="space-y-4">
    <Panel
      :title="t('tags.glossary.title')"
      :eyebrow="t('tags.glossary.eyebrow')"
      :description="t('tags.glossary.description')"
    >
      <template #actions>
        <div class="flex flex-wrap items-center gap-2">
          <UButton
            :label="t('tags.glossary.importBtn')"
            icon="i-heroicons-arrow-up-tray"
            color="neutral"
            variant="outline"
            size="sm"
            @click="openGlossaryUpload"
          />
          <UButton
            :label="t('tags.glossary.exportCsv')"
            icon="i-heroicons-arrow-down-tray"
            color="neutral"
            variant="ghost"
            size="sm"
            @click="exportUntranslated('csv')"
          />
          <UButton
            :label="t('tags.glossary.exportJson')"
            icon="i-heroicons-code-bracket"
            color="neutral"
            variant="ghost"
            size="sm"
            @click="exportUntranslated('json')"
          />
          <UButton
            :label="t('tags.glossary.applyBtn')"
            icon="i-heroicons-arrow-path"
            color="primary"
            variant="soft"
            size="sm"
            :loading="applyingGlossary"
            @click="applyGlossary"
          />
        </div>
      </template>

      <div v-if="loadingStatus" class="grid gap-3 md:grid-cols-4">
        <USkeleton v-for="n in 4" :key="n" class="h-20 rounded-lg" />
      </div>

      <EmptyState
        v-else-if="glossaryError"
        icon="i-heroicons-exclamation-triangle"
        :title="t('settings.failedTitle')"
        :description="t('settings.failedDesc')"
      >
        <template #actions>
          <UButton :label="t('common.retry')" icon="i-heroicons-arrow-path" color="primary" @click="loadGlossaryStatus" />
        </template>
      </EmptyState>

      <div v-else-if="glossaryStatus" class="space-y-4">
        <div class="grid gap-3 md:grid-cols-4">
          <div class="rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
            <p class="flat-kicker text-[10px]">{{ t('tags.glossary.entriesLabel') }}</p>
            <p class="mt-1 font-mono text-lg font-semibold tabular-nums" style="color: var(--app-ink);">
              {{ glossaryStatus.totalLoadedEntries.toLocaleString() }}
            </p>
          </div>
          <div class="rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
            <p class="flat-kicker text-[10px]">{{ t('tags.glossary.filesLabel') }}</p>
            <p class="mt-1 font-mono text-lg font-semibold tabular-nums" style="color: var(--app-ink);">
              {{ glossaryStatus.files.length }}
            </p>
          </div>
          <div class="rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
            <p class="flat-kicker text-[10px]">{{ t('tags.glossary.coverageLabel') }}</p>
            <p class="mt-1 font-mono text-lg font-semibold tabular-nums" style="color: var(--app-ink);">
              {{ glossaryStatus.translatedTags }} / {{ glossaryStatus.totalTags }} ({{ coveragePercent }}%)
            </p>
          </div>
          <div class="rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
            <p class="flat-kicker text-[10px]">{{ t('tags.glossary.untranslatedLabel') }}</p>
            <p class="mt-1 font-mono text-lg font-semibold tabular-nums" style="color: var(--app-ink);">
              {{ glossaryStatus.untranslatedTags.toLocaleString() }}
            </p>
          </div>
        </div>

        <div v-if="glossaryStatus.files.length" class="space-y-2">
          <p class="flat-kicker text-[10px]">{{ t('tags.glossary.loadedFilesTitle') }}</p>
          <div class="grid gap-2 md:grid-cols-2">
            <div
              v-for="file in glossaryStatus.files"
              :key="file.fileName"
              class="flex items-center justify-between gap-3 rounded-lg border px-3.5 py-2.5 text-xs"
              style="border-color: var(--app-border); background: var(--app-surface-sub);"
            >
              <div class="min-w-0">
                <p class="truncate font-mono font-medium" style="color: var(--app-ink);">{{ file.fileName }}</p>
                <p class="mt-0.5" style="color: var(--app-muted);">
                  {{ file.defaultLocale }} · {{ file.entryCount.toLocaleString() }} {{ t('tags.glossary.entriesUnit') }} · {{ formatFileSize(file.sizeBytes) }}
                </p>
              </div>
              <UButton
                icon="i-heroicons-trash"
                color="error"
                variant="ghost"
                size="xs"
                :aria-label="t('common.delete')"
                :title="t('common.delete')"
                @click="deleteGlossaryFile(file.fileName)"
              />
            </div>
          </div>
        </div>
        <p v-else class="text-xs" style="color: var(--app-muted);">
          {{ t('tags.glossary.noFilesHint', { dir: glossaryStatus.directory || 'dictionaries/' }) }}
        </p>
      </div>
    </Panel>

    <UModal v-model:open="glossaryUploadOpen" :title="t('tags.glossary.uploadModalTitle')" :description="t('tags.glossary.uploadModalDesc')">
      <template #body>
        <div class="space-y-4">
          <UFormField :label="t('tags.glossary.fileInputLabel')" required>
            <input
              type="file"
              accept=".csv,.json"
              class="block w-full text-sm file:mr-3 file:rounded-md file:border file:px-3 file:py-1.5 file:text-xs file:font-medium"
              @change="onGlossaryFileSelected"
            >
          </UFormField>
          <UFormField :label="t('tags.glossary.defaultLocaleLabel')">
            <USelect v-model="glossaryForm.defaultLocale" :items="localeSelectOptions" class="w-full" />
          </UFormField>
          <div class="space-y-2 text-xs" style="color: var(--app-ink-2);">
            <label class="flex cursor-pointer items-center gap-2">
              <input v-model="glossaryForm.applyImmediately" type="checkbox" class="rounded">
              <span>{{ t('tags.glossary.applyImmediatelyOption') }}</span>
            </label>
            <label class="flex cursor-pointer items-center gap-2">
              <input v-model="glossaryForm.overwriteExisting" type="checkbox" class="rounded">
              <span>{{ t('tags.glossary.overwriteExistingOption') }}</span>
            </label>
            <label class="flex cursor-pointer items-center gap-2">
              <input v-model="glossaryForm.overwriteManual" type="checkbox" class="rounded">
              <span>{{ t('tags.glossary.overwriteManualOption') }}</span>
            </label>
          </div>
        </div>
      </template>
      <template #footer>
        <div class="flex justify-end gap-2">
          <UButton :label="t('common.cancel')" color="neutral" variant="outline" @click="() => { glossaryUploadOpen = false }" />
          <UButton :label="t('tags.glossary.uploadSubmitBtn')" color="primary" :loading="uploadingGlossary" :disabled="!glossaryForm.file" @click="uploadGlossary" />
        </div>
      </template>
    </UModal>
  </div>
</template>

<script setup lang="ts">
import type { TagGlossaryApplyResultDto, TagGlossaryStatusDto } from '~/types/api'
import { formatFileSize } from '~/utils/format'

const { t, locale } = useI18n()
const { get, post, del } = useApi()
const toast = useToast()

const loadingStatus = ref(true)
const glossaryError = ref(false)
const applyingGlossary = ref(false)
const uploadingGlossary = ref(false)
const glossaryUploadOpen = ref(false)
const glossaryStatus = ref<TagGlossaryStatusDto | null>(null)
const glossaryForm = reactive<{
  file: File | null
  defaultLocale: string
  applyImmediately: boolean
  overwriteExisting: boolean
  overwriteManual: boolean
}>({
  file: null,
  defaultLocale: 'zh-CN',
  applyImmediately: true,
  overwriteExisting: false,
  overwriteManual: false,
})

const localeSelectOptions = [
  { label: '简体中文 (zh-CN)', value: 'zh-CN' },
  { label: '日本語 (ja)', value: 'ja' },
  { label: 'English (en)', value: 'en' },
]

const coveragePercent = computed(() => {
  if (!glossaryStatus.value || !glossaryStatus.value.totalTags) return 0
  return Math.round((glossaryStatus.value.translatedTags / glossaryStatus.value.totalTags) * 100)
})

async function loadGlossaryStatus() {
  loadingStatus.value = true
  glossaryError.value = false
  try {
    glossaryStatus.value = await get<TagGlossaryStatusDto>('/api/tags/glossary/status')
  } catch {
    glossaryError.value = true
  } finally {
    loadingStatus.value = false
  }
}

function openGlossaryUpload() {
  glossaryForm.file = null
  glossaryUploadOpen.value = true
}

function onGlossaryFileSelected(event: Event) {
  const input = event.target as HTMLInputElement
  glossaryForm.file = input.files?.[0] ?? null
}

async function uploadGlossary() {
  if (!glossaryForm.file) return
  uploadingGlossary.value = true
  try {
    const fd = new FormData()
    fd.append('file', glossaryForm.file)
    fd.append('defaultLocale', glossaryForm.defaultLocale)
    fd.append('applyImmediately', String(glossaryForm.applyImmediately))
    fd.append('overwriteExisting', String(glossaryForm.overwriteExisting))
    fd.append('overwriteManual', String(glossaryForm.overwriteManual))

    const res = await post<TagGlossaryApplyResultDto>('/api/tags/glossary/upload', fd)
    toast.add({
      title: t('tags.glossary.appliedToast'),
      description: t('tags.glossary.appliedSummary', { updated: res.tagsUpdated, entries: res.dictionaryEntries }),
      color: 'success',
    })
    glossaryUploadOpen.value = false
    await loadGlossaryStatus()
  } finally {
    uploadingGlossary.value = false
  }
}

async function applyGlossary() {
  applyingGlossary.value = true
  try {
    const res = await post<TagGlossaryApplyResultDto>('/api/tags/glossary/apply', {
      overwriteExisting: false,
      overwriteManual: false,
    })
    toast.add({
      title: t('tags.glossary.appliedToast'),
      description: t('tags.glossary.appliedSummary', { updated: res.tagsUpdated, entries: res.dictionaryEntries }),
      color: 'success',
    })
    await loadGlossaryStatus()
  } finally {
    applyingGlossary.value = false
  }
}

async function deleteGlossaryFile(fileName: string) {
  await del(`/api/tags/glossary/files/${encodeURIComponent(fileName)}`)
  toast.add({ title: t('tags.glossary.fileDeletedToast'), color: 'success' })
  await loadGlossaryStatus()
}

function exportUntranslated(format: 'csv' | 'json') {
  const targetLocale = locale.value.startsWith('ja') ? 'ja' : (locale.value.startsWith('en') ? 'en' : 'zh-CN')
  window.open(`/api/tags/glossary/untranslated?locale=${encodeURIComponent(targetLocale)}&format=${format}`, '_blank')
}

onMounted(() => {
  void loadGlossaryStatus()
})
</script>
