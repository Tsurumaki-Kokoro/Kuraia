<template>
  <div class="flat-page">
    <PageHeader
      :title="t('tags.title')"
      :eyebrow="t('tags.eyebrow')"
      :description="t('tags.description')"
    >
      <template #actions>
        <UButton :label="t('tags.glossary.importBtn')" icon="i-heroicons-arrow-up-tray" color="neutral" variant="outline" @click="openGlossaryUpload" />
        <UButton :label="t('tags.newTag')" icon="i-heroicons-plus" color="primary" @click="openCreate" />
      </template>
      <template #meta>
        <UBadge variant="soft" color="neutral" :label="t('tags.countBadge', { count: data?.totalItems ?? 0 })" />
        <UBadge variant="soft" color="neutral" :label="t('tags.categoriesBadge', { count: categories.length })" />
      </template>
    </PageHeader>

    <Panel
      :title="t('tags.glossary.title')"
      :eyebrow="t('tags.glossary.eyebrow')"
      :description="t('tags.glossary.description')"
    >
      <template #actions>
        <div class="flex flex-wrap items-center gap-2">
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

      <div v-if="glossaryStatus" class="space-y-4">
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

    <Panel :title="t('tags.panelTitle')" :eyebrow="t('tags.panelEyebrow')" :description="t('tags.panelDesc')">
      <template #actions>
        <div class="flex flex-wrap items-center gap-2">
          <button
            type="button"
            class="quick-pill"
            :class="{ 'quick-pill-on': untranslatedOnly }"
            @click="untranslatedOnly = !untranslatedOnly; page = 1"
          >
            <span>{{ t('tags.untranslatedOnly') }}</span>
          </button>
          <UInput v-model="search" :placeholder="t('tags.searchPlaceholder')" icon="i-heroicons-magnifying-glass" class="w-72" />
        </div>
      </template>

      <div v-if="pending" class="space-y-2">
        <USkeleton v-for="n in 8" :key="n" class="h-12 rounded-lg" />
      </div>

      <EmptyState
        v-else-if="error"
        icon="i-heroicons-exclamation-triangle"
        :title="t('tags.failedTitle')"
        :description="t('tags.failedDesc')"
      >
        <template #actions>
          <UButton :label="t('common.retry')" icon="i-heroicons-arrow-path" color="primary" @click="refresh()" />
        </template>
      </EmptyState>

      <EmptyState
        v-else-if="!data?.items?.length"
        icon="i-heroicons-tag"
        :title="t('tags.emptyTitle')"
        :description="t('tags.emptyDesc')"
      >
        <template #actions>
          <UButton :label="t('tags.createTag')" color="primary" @click="openCreate" />
        </template>
      </EmptyState>

      <template v-else>
        <UTable :data="tableRows" :columns="cols">
          <template #name-cell="{ row }">
            <div>
              <NuxtLink
                :to="{ path: '/illustrations', query: { tagIds: [row.original.id] } }"
                class="font-medium hover:underline"
                style="color: var(--app-ink);"
              >
                {{ formatTagDisplayName(row.original, locale) }}
              </NuxtLink>
              <div class="mt-0.5 flex flex-wrap items-center gap-1.5 text-[11px]" style="color: var(--app-muted);">
                <span>{{ row.original.category || t('tags.uncategorized') }}</span>
                <UBadge
                  v-for="loc in row.original.localeBadges"
                  :key="loc"
                  :label="loc"
                  size="xs"
                  color="neutral"
                  variant="soft"
                />
                <span v-if="row.original.aliasCount > 0">
                  · {{ t('tags.aliasCount', { count: row.original.aliasCount }) }}
                </span>
              </div>
            </div>
          </template>

          <template #actions-cell="{ row }">
            <div class="flex gap-1">
              <UButton icon="i-heroicons-pencil-square" color="neutral" variant="ghost" size="xs" @click="openEdit(row.original)" />
              <UButton icon="i-heroicons-trash" color="error" variant="ghost" size="xs" @click="confirmDelete(row.original)" />
            </div>
          </template>
        </UTable>

        <div v-if="data.totalPages > 1" class="mt-6 flex justify-center">
          <UPagination v-model:page="page" :total="data.totalItems" :items-per-page="pageSize" show-edges />
        </div>
      </template>
    </Panel>

    <UModal v-model:open="formOpen" :title="editingTag ? t('tags.editTag') : t('tags.newTag')">
      <template #body>
        <div class="space-y-4">
          <UFormField :label="t('tags.nameLabel')" required>
            <UInput v-model="form.name" :placeholder="t('tags.namePlaceholder')" @keyup.enter="save" />
          </UFormField>
          <UFormField :label="t('tags.categoryLabel')">
            <UInput v-model="form.category" :placeholder="t('tags.categoryPlaceholder')" list="category-list" @keyup.enter="save" />
            <datalist id="category-list">
              <option v-for="category in categories" :key="category" :value="category" />
            </datalist>
          </UFormField>
          <div class="grid gap-3 md:grid-cols-3">
            <UFormField :label="t('tags.zhLabel')">
              <UInput v-model="form.zhCN" :placeholder="t('tags.zhPlaceholder')" />
            </UFormField>
            <UFormField :label="t('tags.jaLabel')">
              <UInput v-model="form.ja" :placeholder="t('tags.jaPlaceholder')" />
            </UFormField>
            <UFormField :label="t('tags.enLabel')">
              <UInput v-model="form.en" :placeholder="t('tags.enPlaceholder')" />
            </UFormField>
          </div>
          <UFormField :label="t('tags.aliasesLabel')">
            <UInput v-model="form.aliasesText" :placeholder="t('tags.aliasesPlaceholder')" />
          </UFormField>
          <p v-if="formError" class="text-sm text-red-500">{{ formError }}</p>
        </div>
      </template>
      <template #footer>
        <div class="flex justify-end gap-2">
          <UButton :label="t('common.cancel')" color="neutral" variant="outline" @click="() => { formOpen = false }" />
          <UButton :label="t('common.save')" color="primary" @click="save" />
        </div>
      </template>
    </UModal>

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

    <UModal v-model:open="deleteOpen" :title="t('tags.deleteTitle')">
      <template #body>
        <p class="text-sm" style="color: var(--app-muted);">
          {{ t('tags.deletePrefix') }} <strong style="color: var(--app-ink);">"{{ deleteTarget?.name }}"</strong>?
          <template v-if="deleteTarget?.usageCount">
            {{ t('tags.deleteUsedDesc', { count: deleteTarget.usageCount }) }}
          </template>
          <template v-else>
            {{ t('tags.deleteUnusedDesc') }}
          </template>
        </p>
      </template>
      <template #footer>
        <div class="flex justify-end gap-2">
          <UButton :label="t('common.cancel')" color="neutral" variant="outline" @click="() => { deleteOpen = false }" />
          <UButton :label="t('common.delete')" color="error" @click="doDelete" />
        </div>
      </template>
    </UModal>
  </div>
</template>

<script setup lang="ts">
import type { TagGlossaryApplyResultDto, TagGlossaryStatusDto, TagListItemDto } from '~/types/api'
import { formatFileSize } from '~/utils/format'
import { buildTagDisplayNamesJson, formatTagDisplayName, parseTagDisplayNames } from '~/utils/tagDisplay'

const { t, locale } = useI18n()
const { get, post, put, del } = useApi()
const toast = useToast()
const page = ref(1)
const pageSize = 20
const search = ref('')
const untranslatedOnly = ref(false)
const formOpen = ref(false)
const deleteOpen = ref(false)
const glossaryUploadOpen = ref(false)
const applyingGlossary = ref(false)
const uploadingGlossary = ref(false)
const editingTag = ref<TagListItemDto | null>(null)
const deleteTarget = ref<TagListItemDto | null>(null)
const glossaryStatus = ref<TagGlossaryStatusDto | null>(null)
const form = reactive({ name: '', category: '', zhCN: '', ja: '', en: '', aliasesText: '' })
const formError = ref('')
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

const { data: catData } = useLazyFetch<string[]>('/api/tags/categories')
const categories = computed(() => catData.value ?? [])

const query = computed(() => {
  const q: Record<string, unknown> = { page: page.value, pageSize }
  if (search.value) q.search = search.value
  if (untranslatedOnly.value) q.untranslatedOnly = true
  return q
})

const { data, pending, error, refresh } = useLazyFetch<{ items: TagListItemDto[]; totalItems: number; totalPages: number }>('/api/tags', { query })

const coveragePercent = computed(() => {
  if (!glossaryStatus.value || !glossaryStatus.value.totalTags) return 0
  return Math.round((glossaryStatus.value.translatedTags / glossaryStatus.value.totalTags) * 100)
})

const cols = computed(() => [
  { accessorKey: 'name', header: t('tags.cols.tag'), cell: 'name-cell' },
  { accessorKey: 'categoryLabel', header: t('tags.cols.category') },
  { accessorKey: 'usageCount', header: t('tags.cols.usage') },
  { accessorKey: 'actions', header: t('common.actions'), cell: 'actions-cell' },
])

const tableRows = computed(() => (data.value?.items ?? []).map(tag => {
  const parsed = parseTagDisplayNames(tag.displayNamesJson)
  return {
    ...tag,
    categoryLabel: tag.category || '—',
    localeBadges: Object.keys(parsed.locales),
    aliasCount: parsed.aliases.length,
  }
}))

async function loadGlossaryStatus() {
  try {
    glossaryStatus.value = await get<TagGlossaryStatusDto>('/api/tags/glossary/status')
  } catch {
    // Silent if offline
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
    await Promise.all([loadGlossaryStatus(), refresh()])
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
    await Promise.all([loadGlossaryStatus(), refresh()])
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

function openCreate() {
  editingTag.value = null
  form.name = ''
  form.category = ''
  form.zhCN = ''
  form.ja = ''
  form.en = ''
  form.aliasesText = ''
  formError.value = ''
  formOpen.value = true
}

function openEdit(tag: TagListItemDto) {
  editingTag.value = tag
  const parsed = parseTagDisplayNames(tag.displayNamesJson)
  form.name = tag.name
  form.category = tag.category || ''
  form.zhCN = parsed.zhCN
  form.ja = parsed.ja
  form.en = parsed.en
  form.aliasesText = parsed.aliases.join(', ')
  formError.value = ''
  formOpen.value = true
}

async function save() {
  formError.value = ''
  if (!form.name.trim()) {
    formError.value = t('tags.nameRequired')
    return
  }

  try {
    const displayNamesJson = buildTagDisplayNamesJson({
      zhCN: form.zhCN,
      ja: form.ja,
      en: form.en,
      aliasesText: form.aliasesText,
      isManual: true,
    })

    const body = {
      name: form.name.trim(),
      category: form.category.trim() || null,
      displayNamesJson,
    }

    if (editingTag.value) {
      await put(`/api/tags/${editingTag.value.id}`, body)
      toast.add({ title: t('tags.updatedToast'), color: 'success' })
    } else {
      await post('/api/tags', body)
      toast.add({ title: t('tags.createdToast'), color: 'success' })
    }

    formOpen.value = false
    await Promise.all([refresh(), loadGlossaryStatus()])
  } catch (error: any) {
    if (error.status === 409) {
      formError.value = error.data?.error || t('tags.duplicateName')
    }
  }
}

function confirmDelete(tag: TagListItemDto) {
  deleteTarget.value = tag
  deleteOpen.value = true
}

async function doDelete() {
  if (!deleteTarget.value) return
  await del(`/api/tags/${deleteTarget.value.id}`)
  toast.add({ title: t('tags.deletedToast'), color: 'success' })
  deleteOpen.value = false
  await Promise.all([refresh(), loadGlossaryStatus()])
}

watchDebounced(search, () => {
  page.value = 1
}, { debounce: 300 })

onMounted(() => {
  void loadGlossaryStatus()
})
</script>
