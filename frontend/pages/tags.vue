<template>
  <div class="flat-page">
    <PageHeader
      :title="t('tags.title')"
      :eyebrow="t('tags.eyebrow')"
      :description="t('tags.description')"
    >
      <template #actions>
        <UButton to="/settings?tab=glossary" :label="t('tags.glossary.manageBtn')" icon="i-heroicons-book-open" color="neutral" variant="outline" />
        <UButton :label="t('tags.newTag')" icon="i-heroicons-plus" color="primary" @click="openCreate" />
      </template>
      <template #meta>
        <UBadge variant="soft" color="neutral" :label="t('tags.countBadge', { count: data?.totalItems ?? 0 })" />
        <UBadge variant="soft" color="neutral" :label="t('tags.categoriesBadge', { count: categories.length })" />
      </template>
    </PageHeader>

    <div
      v-if="glossaryStatus"
      class="flex flex-wrap items-center justify-between gap-3 rounded-lg border px-4 py-2.5 text-xs"
      style="border-color: var(--app-border); background: var(--app-surface);"
    >
      <div class="flex flex-wrap items-center gap-2" style="color: var(--app-ink-2);">
        <UIcon name="i-heroicons-book-open" class="h-4 w-4 shrink-0" style="color: var(--app-accent);" />
        <span class="font-semibold" style="color: var(--app-ink);">{{ t('tags.glossary.title') }}</span>
        <span style="color: var(--app-muted);">
          {{ t('tags.glossary.compactSummary', { entries: glossaryStatus.totalLoadedEntries.toLocaleString(), translated: glossaryStatus.translatedTags, total: glossaryStatus.totalTags, percent: coveragePercent }) }}
        </span>
      </div>
      <UButton
        to="/settings?tab=glossary"
        :label="t('tags.glossary.manageBtn')"
        color="primary"
        variant="ghost"
        size="xs"
        trailing-icon="i-heroicons-arrow-right"
      />
    </div>

    <Panel :title="t('tags.panelTitle')" :eyebrow="t('tags.panelEyebrow')" :description="t('tags.panelDesc')">
      <template #actions>
        <div class="flex flex-wrap items-center gap-2">
          <div class="segmented-control">
            <button
              v-for="tab in sourceTabs"
              :key="tab.value || 'all'"
              type="button"
              :class="selectedSourceTab === tab.value ? 'segmented-control-on' : ''"
              :aria-pressed="selectedSourceTab === tab.value"
              @click="selectedSourceTab = tab.value; page = 1"
            >
              <UIcon v-if="tab.icon" :name="tab.icon" class="h-3.5 w-3.5" />
              <span>{{ tab.label }}</span>
            </button>
          </div>
          <button
            type="button"
            class="quick-pill"
            :class="{ 'quick-pill-on': untranslatedOnly }"
            :aria-pressed="untranslatedOnly"
            @click="untranslatedOnly = !untranslatedOnly; page = 1"
          >
            <span>{{ t('tags.untranslatedOnly') }}</span>
          </button>
          <UInput v-model="search" :placeholder="t('tags.searchPlaceholder')" icon="i-heroicons-magnifying-glass" class="w-full sm:w-64" />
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
        <div class="overflow-x-auto">
          <UTable :data="tableRows" :columns="cols">
            <template #name-cell="{ row }">
              <div>
                <NuxtLink
                  :to="{ path: '/illustrations', query: { tagIds: [row.original.id] } }"
                  class="font-medium hover:underline"
                  style="color: var(--app-ink);"
                >
                  {{ formatTagDisplayName(row.original, locale, prefs.tagDisplayFormat) }}
                </NuxtLink>
                <div class="mt-1 flex flex-wrap items-center gap-1.5 text-[11px]" style="color: var(--app-muted);">
                  <span>{{ row.original.category || t('tags.uncategorized') }}</span>
                  <span
                    v-for="src in row.original.sourceBadges"
                    :key="src.source"
                    class="inline-flex items-center gap-1 rounded-full border px-1.5 py-0.5 text-[10px] font-semibold"
                    :class="`tag-chip-${src.source}`"
                  >
                    <UIcon :name="TAG_SOURCE_META[src.source].icon" class="h-2.5 w-2.5" />
                    <span>{{ t(`tagSources.${src.source}`) }} · {{ src.count }}</span>
                  </span>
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
                <UButton
                  icon="i-heroicons-pencil-square"
                  color="neutral"
                  variant="ghost"
                  size="xs"
                  :aria-label="t('tags.editTag')"
                  :title="t('tags.editTag')"
                  @click="openEdit(row.original)"
                />
                <UButton
                  icon="i-heroicons-trash"
                  color="error"
                  variant="ghost"
                  size="xs"
                  :aria-label="t('common.delete')"
                  :title="t('common.delete')"
                  @click="confirmDelete(row.original)"
                />
              </div>
            </template>
          </UTable>
        </div>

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
          <p v-if="formError" class="text-sm text-danger">{{ formError }}</p>
        </div>
      </template>
      <template #footer>
        <div class="flex justify-end gap-2">
          <UButton :label="t('common.cancel')" color="neutral" variant="outline" @click="() => { formOpen = false }" />
          <UButton :label="t('common.save')" color="primary" :loading="saving" @click="save" />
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
          <UButton :label="t('common.delete')" color="error" :loading="deleting" @click="doDelete" />
        </div>
      </template>
    </UModal>
  </div>
</template>

<script setup lang="ts">
import type { TagGlossaryStatusDto, TagListItemDto } from '~/types/api'
import { TAG_SOURCE_META, type TagSourceKey } from '~/composables/useTagDisplayPrefs'
import { buildTagDisplayNamesJson, formatTagDisplayName, parseTagDisplayNames } from '~/utils/tagDisplay'

const { t, locale } = useI18n()
const { prefs } = useUserPrefs()
const { get, post, put, del } = useApi()
const toast = useToast()
const page = ref(1)
const pageSize = 20
const search = ref('')
const selectedSourceTab = ref<'' | TagSourceKey>('')
const untranslatedOnly = ref(false)
const formOpen = ref(false)
const deleteOpen = ref(false)
const editingTag = ref<TagListItemDto | null>(null)
const deleteTarget = ref<TagListItemDto | null>(null)
const glossaryStatus = ref<TagGlossaryStatusDto | null>(null)
const form = reactive({ name: '', category: '', zhCN: '', ja: '', en: '', aliasesText: '' })
const formError = ref('')
const saving = ref(false)
const deleting = ref(false)

const { data: catData } = useLazyFetch<string[]>('/api/tags/categories')
const categories = computed(() => catData.value ?? [])

const sourceTabs = computed<Array<{ value: '' | TagSourceKey; label: string; icon?: string }>>(() => [
  { value: '', label: t('tags.sourceTabs.all') },
  { value: 'ai', label: t('tags.sourceTabs.ai'), icon: TAG_SOURCE_META.ai.icon },
  { value: 'pixiv', label: t('tags.sourceTabs.pixiv'), icon: TAG_SOURCE_META.pixiv.icon },
  { value: 'manual', label: t('tags.sourceTabs.manual'), icon: TAG_SOURCE_META.manual.icon },
])

const query = computed(() => {
  const q: Record<string, unknown> = {
    page: page.value,
    pageSize,
    sortBy: 'usageCount',
    sortDirection: 'desc',
  }
  if (search.value) q.search = search.value
  if (selectedSourceTab.value) q.source = selectedSourceTab.value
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
  const sourceBadges: Array<{ source: TagSourceKey; count: number }> = []
  if (tag.manualUsageCount > 0) sourceBadges.push({ source: 'manual', count: tag.manualUsageCount })
  if (tag.pixivUsageCount > 0) sourceBadges.push({ source: 'pixiv', count: tag.pixivUsageCount })
  if (tag.aiUsageCount > 0) sourceBadges.push({ source: 'ai', count: tag.aiUsageCount })
  return {
    ...tag,
    categoryLabel: tag.category || '—',
    sourceBadges,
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

  saving.value = true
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
  } finally {
    saving.value = false
  }
}

function confirmDelete(tag: TagListItemDto) {
  deleteTarget.value = tag
  deleteOpen.value = true
}

async function doDelete() {
  if (!deleteTarget.value) return
  deleting.value = true
  try {
    await del(`/api/tags/${deleteTarget.value.id}`)
    toast.add({ title: t('tags.deletedToast'), color: 'success' })
    deleteOpen.value = false
    await Promise.all([refresh(), loadGlossaryStatus()])
  } finally {
    deleting.value = false
  }
}

watchDebounced(search, () => {
  page.value = 1
}, { debounce: 300 })

onMounted(() => {
  void loadGlossaryStatus()
})
</script>
