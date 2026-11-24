<template>
  <div class="flat-page">
    <PageHeader
      title="Tags"
      eyebrow="Catalog"
      description="Shape the shared vocabulary used to label illustrations, keep naming clean, and manage categories consistently."
    >
      <template #actions>
        <UButton label="New tag" icon="i-heroicons-plus" color="primary" @click="openCreate" />
      </template>
      <template #meta>
        <UBadge variant="soft" color="neutral" :label="`${data?.totalItems ?? 0} tags`" />
        <UBadge variant="soft" color="neutral" :label="`${categories.length} categories`" />
      </template>
    </PageHeader>

    <Panel title="Tag library" eyebrow="Directory" description="Search existing labels, group them by category, and resolve duplicate naming before metadata spreads further.">
      <template #actions>
        <UInput v-model="search" placeholder="Search tags" icon="i-heroicons-magnifying-glass" class="w-72" />
      </template>

      <div v-if="pending" class="space-y-2">
        <USkeleton v-for="n in 8" :key="n" class="h-12 rounded-lg" />
      </div>

      <EmptyState
        v-else-if="error"
        icon="i-heroicons-exclamation-triangle"
        title="Failed to load tags"
        description="Could not fetch the tag directory from the server."
      >
        <template #actions>
          <UButton label="Retry" icon="i-heroicons-arrow-path" color="primary" @click="refresh()" />
        </template>
      </EmptyState>

      <EmptyState
        v-else-if="!data?.items?.length"
        icon="i-heroicons-tag"
        title="No tags yet"
        description="Create your first tag to start organizing illustrations."
      >
        <template #actions>
          <UButton label="Create tag" color="primary" @click="openCreate" />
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
              <p class="text-xs" style="color: var(--app-muted);">{{ row.original.category || 'Uncategorized' }}</p>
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

    <UModal v-model:open="formOpen" :title="editingTag ? 'Edit tag' : 'New tag'">
      <template #body>
        <div class="space-y-4">
          <UFormField label="Name" required>
            <UInput v-model="form.name" placeholder="Tag name" @keyup.enter="save" />
          </UFormField>
          <UFormField label="Category">
            <UInput v-model="form.category" placeholder="Optional category" list="category-list" @keyup.enter="save" />
            <datalist id="category-list">
              <option v-for="category in categories" :key="category" :value="category" />
            </datalist>
          </UFormField>
          <p v-if="formError" class="text-sm text-red-500">{{ formError }}</p>
        </div>
      </template>
      <template #footer>
        <div class="flex justify-end gap-2">
          <UButton label="Cancel" color="neutral" variant="outline" @click="() => { formOpen = false }" />
          <UButton label="Save" color="primary" @click="save" />
        </div>
      </template>
    </UModal>

    <UModal v-model:open="deleteOpen" title="Delete tag">
      <template #body>
        <p class="text-sm" style="color: var(--app-muted);">
          Delete <strong style="color: var(--app-ink);">"{{ deleteTarget?.name }}"</strong>?
          <template v-if="deleteTarget?.usageCount">
            This removes the tag from <strong>{{ deleteTarget.usageCount }}</strong> linked illustrations.
          </template>
          <template v-else>
            This tag is not currently assigned to any illustrations.
          </template>
        </p>
      </template>
      <template #footer>
        <div class="flex justify-end gap-2">
          <UButton label="Cancel" color="neutral" variant="outline" @click="() => { deleteOpen = false }" />
          <UButton label="Delete" color="error" @click="doDelete" />
        </div>
      </template>
    </UModal>
  </div>
</template>

<script setup lang="ts">
import type { TagListItemDto } from '~/types/api'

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

const cols = [
  { accessorKey: 'name', header: 'Tag', cell: 'name-cell' },
  { accessorKey: 'categoryLabel', header: 'Category' },
  { accessorKey: 'usageCount', header: 'Usage' },
  { accessorKey: 'actions', header: 'Actions', cell: 'actions-cell' },
]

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
    formError.value = 'Name is required'
    return
  }

  try {
    const body = {
      name: form.name.trim(),
      category: form.category.trim() || null,
    }

    if (editingTag.value) {
      await put(`/api/tags/${editingTag.value.id}`, body)
      toast.add({ title: 'Tag updated', color: 'success' })
    } else {
      await post('/api/tags', body)
      toast.add({ title: 'Tag created', color: 'success' })
    }

    formOpen.value = false
    refresh()
  } catch (error: any) {
    if (error.status === 409) {
      formError.value = error.data?.error || 'Duplicate name'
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
  toast.add({ title: 'Tag deleted', color: 'success' })
  deleteOpen.value = false
  refresh()
}

watchDebounced(search, () => {
  page.value = 1
}, { debounce: 300 })
</script>
