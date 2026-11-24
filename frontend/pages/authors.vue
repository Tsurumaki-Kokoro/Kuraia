<template>
  <div class="flat-page">
    <PageHeader
      title="Authors"
      eyebrow="Catalog"
      description="Maintain creator records, clean up naming conflicts, and keep author metadata consistent across the archive."
    >
      <template #actions>
        <UButton label="New author" icon="i-heroicons-plus" color="primary" @click="openCreate" />
      </template>
      <template #meta>
        <UBadge variant="soft" color="neutral" :label="`${data?.totalItems ?? 0} authors`" />
      </template>
    </PageHeader>

    <Panel title="Author library" eyebrow="Directory" description="Search, edit, and remove author records used by illustration assignments.">
      <template #actions>
        <UInput v-model="search" placeholder="Search authors" icon="i-heroicons-magnifying-glass" class="w-72" />
      </template>

      <div v-if="pending" class="space-y-2">
        <USkeleton v-for="n in 8" :key="n" class="h-12 rounded-lg" />
      </div>

      <EmptyState
        v-else-if="error"
        icon="i-heroicons-exclamation-triangle"
        title="Failed to load authors"
        description="Could not fetch the author directory from the server."
      >
        <template #actions>
          <UButton label="Retry" icon="i-heroicons-arrow-path" color="primary" @click="refresh()" />
        </template>
      </EmptyState>

      <EmptyState
        v-else-if="!data?.items?.length"
        icon="i-heroicons-user-group"
        title="No authors yet"
        description="Create author records to start assigning creators to illustrations."
      >
        <template #actions>
          <UButton label="Create author" color="primary" @click="openCreate" />
        </template>
      </EmptyState>

      <template v-else>
        <UTable :data="tableRows" :columns="cols">
          <template #name-cell="{ row }">
            <div>
              <NuxtLink
                :to="{ path: '/illustrations', query: { authorIds: [row.original.id] } }"
                class="font-medium hover:underline"
                style="color: var(--app-ink);"
              >
                {{ row.original.name }}
              </NuxtLink>
              <p class="text-xs" style="color: var(--app-muted);">{{ row.original.avatarPath || 'No avatar path' }}</p>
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

    <UModal v-model:open="formOpen" :title="editingId ? 'Edit author' : 'New author'">
      <template #body>
        <div class="space-y-4">
          <UFormField label="Name" required>
            <UInput v-model="form.name" placeholder="Author name" @keyup.enter="save" />
          </UFormField>
          <UFormField label="Description">
            <UTextarea v-model="form.description" placeholder="Short note about this author" />
          </UFormField>
          <UFormField label="Avatar path">
            <UInput v-model="form.avatarPath" placeholder="Optional image path" @keyup.enter="save" />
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

    <UModal v-model:open="deleteOpen" title="Delete author">
      <template #body>
        <p class="text-sm" style="color: var(--app-muted);">
          Delete <strong style="color: var(--app-ink);">"{{ deleteTarget?.name }}"</strong>?
          <template v-if="deleteTarget?.illustrationCount">
            This unlinks the author from <strong>{{ deleteTarget.illustrationCount }}</strong> illustrations.
          </template>
          <template v-else>
            This author has no linked illustrations.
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
import type { AuthorListItemDto } from '~/types/api'
import { formatDate } from '~/utils/format'

const { post, put, del } = useApi()
const toast = useToast()
const page = ref(1)
const pageSize = 20
const search = ref('')
const formOpen = ref(false)
const deleteOpen = ref(false)
const editingId = ref<string | null>(null)
const deleteTarget = ref<AuthorListItemDto | null>(null)
const form = reactive({ name: '', description: '', avatarPath: '' })
const formError = ref('')

const query = computed(() => {
  const q: Record<string, unknown> = { page: page.value, pageSize }
  if (search.value) q.search = search.value
  return q
})

const { data, pending, error, refresh } = useLazyFetch<{ items: AuthorListItemDto[]; totalItems: number; totalPages: number }>('/api/authors', { query })

const cols = [
  { accessorKey: 'name', header: 'Author', cell: 'name-cell' },
  { accessorKey: 'descriptionLabel', header: 'Description' },
  { accessorKey: 'illustrationCount', header: 'Illustrations' },
  { accessorKey: 'updatedAtLabel', header: 'Updated' },
  { accessorKey: 'actions', header: 'Actions', cell: 'actions-cell' },
]

const tableRows = computed(() => (data.value?.items ?? []).map(author => ({
  ...author,
  descriptionLabel: author.description || '—',
  updatedAtLabel: formatDate(author.updatedAt),
})))

function openCreate() {
  editingId.value = null
  form.name = ''
  form.description = ''
  form.avatarPath = ''
  formError.value = ''
  formOpen.value = true
}

function openEdit(author: AuthorListItemDto) {
  editingId.value = author.id
  form.name = author.name
  form.description = author.description || ''
  form.avatarPath = author.avatarPath || ''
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
      description: form.description.trim() || null,
      avatarPath: form.avatarPath.trim() || null,
    }

    if (editingId.value) {
      await put(`/api/authors/${editingId.value}`, body)
      toast.add({ title: 'Author updated', color: 'success' })
    } else {
      await post('/api/authors', body)
      toast.add({ title: 'Author created', color: 'success' })
    }

    formOpen.value = false
    refresh()
  } catch (error: any) {
    if (error.status === 409) {
      formError.value = error.data?.error || 'Duplicate name'
    }
  }
}

function confirmDelete(author: AuthorListItemDto) {
  deleteTarget.value = author
  deleteOpen.value = true
}

async function doDelete() {
  if (!deleteTarget.value) return
  await del(`/api/authors/${deleteTarget.value.id}`)
  toast.add({ title: 'Author deleted', color: 'success' })
  deleteOpen.value = false
  refresh()
}

watchDebounced(search, () => {
  page.value = 1
}, { debounce: 300 })
</script>
