<template>
  <div class="flat-page">
    <PageHeader
      :title="t('tags.title')"
      :eyebrow="t('tags.eyebrow')"
      :description="t('tags.description')"
    >
      <template #actions>
        <UButton :label="t('tags.newTag')" icon="i-heroicons-plus" color="primary" @click="openCreate" />
      </template>
      <template #meta>
        <UBadge variant="soft" color="neutral" :label="t('tags.countBadge', { count: data?.totalItems ?? 0 })" />
        <UBadge variant="soft" color="neutral" :label="t('tags.categoriesBadge', { count: categories.length })" />
      </template>
    </PageHeader>

    <Panel :title="t('tags.panelTitle')" :eyebrow="t('tags.panelEyebrow')" :description="t('tags.panelDesc')">
      <template #actions>
        <UInput v-model="search" :placeholder="t('tags.searchPlaceholder')" icon="i-heroicons-magnifying-glass" class="w-72" />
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
                {{ row.original.name }}
              </NuxtLink>
              <p class="text-xs" style="color: var(--app-muted);">{{ row.original.category || t('tags.uncategorized') }}</p>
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
import type { TagListItemDto } from '~/types/api'

const { t } = useI18n()
const { post, put, del } = useApi()
const toast = useToast()
const page = ref(1)
const pageSize = 20
const search = ref('')
const formOpen = ref(false)
const deleteOpen = ref(false)
const editingTag = ref<TagListItemDto | null>(null)
const deleteTarget = ref<TagListItemDto | null>(null)
const form = reactive({ name: '', category: '' })
const formError = ref('')

const { data: catData } = useLazyFetch<string[]>('/api/tags/categories')
const categories = computed(() => catData.value ?? [])

const query = computed(() => {
  const q: Record<string, unknown> = { page: page.value, pageSize }
  if (search.value) q.search = search.value
  return q
})

const { data, pending, error, refresh } = useLazyFetch<{ items: TagListItemDto[]; totalItems: number; totalPages: number }>('/api/tags', { query })

const cols = computed(() => [
  { accessorKey: 'name', header: t('tags.cols.tag'), cell: 'name-cell' },
  { accessorKey: 'categoryLabel', header: t('tags.cols.category') },
  { accessorKey: 'usageCount', header: t('tags.cols.usage') },
  { accessorKey: 'actions', header: t('common.actions'), cell: 'actions-cell' },
])

const tableRows = computed(() => (data.value?.items ?? []).map(tag => ({
  ...tag,
  categoryLabel: tag.category || '—',
})))

function openCreate() {
  editingTag.value = null
  form.name = ''
  form.category = ''
  formError.value = ''
  formOpen.value = true
}

function openEdit(tag: TagListItemDto) {
  editingTag.value = tag
  form.name = tag.name
  form.category = tag.category || ''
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
    const body = {
      name: form.name.trim(),
      category: form.category.trim() || null,
    }

    if (editingTag.value) {
      await put(`/api/tags/${editingTag.value.id}`, body)
      toast.add({ title: t('tags.updatedToast'), color: 'success' })
    } else {
      await post('/api/tags', body)
      toast.add({ title: t('tags.createdToast'), color: 'success' })
    }

    formOpen.value = false
    refresh()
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
  refresh()
}

watchDebounced(search, () => {
  page.value = 1
}, { debounce: 300 })
</script>
