<template>
  <div class="flat-page">
    <PageHeader
      :title="t('authors.title')"
      :eyebrow="t('authors.eyebrow')"
      :description="t('authors.description')"
    >
      <template #actions>
        <UButton :label="t('authors.newAuthor')" icon="i-heroicons-plus" color="primary" @click="openCreate" />
      </template>
      <template #meta>
        <UBadge variant="soft" color="neutral" :label="t('authors.countBadge', { count: data?.totalItems ?? 0 })" />
      </template>
    </PageHeader>

    <Panel :title="t('authors.panelTitle')" :eyebrow="t('authors.panelEyebrow')" :description="t('authors.panelDesc')">
      <template #actions>
        <UInput v-model="search" :placeholder="t('authors.searchPlaceholder')" icon="i-heroicons-magnifying-glass" class="w-full sm:w-72" />
      </template>

      <div v-if="pending" class="space-y-2">
        <USkeleton v-for="n in 8" :key="n" class="h-12 rounded-lg" />
      </div>

      <EmptyState
        v-else-if="error"
        icon="i-heroicons-exclamation-triangle"
        :title="t('authors.failedTitle')"
        :description="t('authors.failedDesc')"
      >
        <template #actions>
          <UButton :label="t('common.retry')" icon="i-heroicons-arrow-path" color="primary" @click="refresh()" />
        </template>
      </EmptyState>

      <EmptyState
        v-else-if="!data?.items?.length"
        icon="i-heroicons-user-group"
        :title="t('authors.emptyTitle')"
        :description="t('authors.emptyDesc')"
      >
        <template #actions>
          <UButton :label="t('authors.createAuthor')" color="primary" @click="openCreate" />
        </template>
      </EmptyState>

      <template v-else>
        <div class="overflow-x-auto">
          <UTable :data="tableRows" :columns="cols">
            <template #name-cell="{ row }">
              <div class="flex items-center gap-3">
                <div
                  class="flex h-9 w-9 shrink-0 items-center justify-center overflow-hidden rounded-full border"
                  style="border-color: var(--app-border); background: var(--app-surface-sub);"
                >
                  <img
                    v-if="row.original.avatarPath && !brokenAvatars[row.original.id]"
                    :src="`/api/authors/${row.original.id}/avatar`"
                    :alt="row.original.name"
                    class="h-full w-full object-cover"
                    @error="brokenAvatars[row.original.id] = true"
                  >
                  <UIcon v-else name="i-heroicons-user" class="h-4 w-4" style="color: var(--app-muted);" />
                </div>
                <div class="min-w-0">
                  <div class="flex flex-wrap items-center gap-2">
                    <NuxtLink
                      :to="{ path: '/illustrations', query: { authorIds: [row.original.id] } }"
                      class="font-medium hover:underline"
                      style="color: var(--app-ink);"
                    >
                      {{ row.original.name }}
                    </NuxtLink>
                    <a
                      v-for="ext in (row.original.externalAccounts ?? [])"
                      :key="`${ext.platform}-${ext.externalUserId}`"
                      :href="ext.profileUrl || `https://www.pixiv.net/users/${ext.externalUserId}`"
                      target="_blank"
                      rel="noopener noreferrer"
                      class="inline-flex items-center gap-1 rounded px-1.5 py-0.5 text-[11px] font-mono hover:opacity-80"
                      style="background: color-mix(in srgb, var(--app-accent) 12%, transparent); color: var(--app-accent);"
                    >
                      <span>{{ ext.platform }}:{{ ext.externalUserId }}</span>
                      <UIcon name="i-heroicons-arrow-top-right-on-square" class="h-3 w-3" />
                    </a>
                  </div>
                  <p v-if="!row.original.avatarPath" class="text-xs" style="color: var(--app-muted);">{{ t('authors.noAvatar') }}</p>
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
                  :aria-label="t('authors.editAuthor')"
                  :title="t('authors.editAuthor')"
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

    <UModal v-model:open="formOpen" :title="editingId ? t('authors.editAuthor') : t('authors.newAuthor')">
      <template #body>
        <div class="space-y-4">
          <UFormField :label="t('authors.nameLabel')" required>
            <UInput v-model="form.name" :placeholder="t('authors.namePlaceholder')" @keyup.enter="save" />
          </UFormField>
          <UFormField :label="t('authors.descLabel')">
            <UTextarea v-model="form.description" :placeholder="t('authors.descPlaceholder')" />
          </UFormField>
          <UFormField :label="t('authors.avatarLabel')">
            <UInput v-model="form.avatarPath" :placeholder="t('authors.avatarPlaceholder')" @keyup.enter="save" />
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

    <UModal v-model:open="deleteOpen" :title="t('authors.deleteTitle')">
      <template #body>
        <p class="text-sm" style="color: var(--app-muted);">
          {{ t('authors.deletePrefix') }} <strong style="color: var(--app-ink);">"{{ deleteTarget?.name }}"</strong>?
          <template v-if="deleteTarget?.illustrationCount">
            {{ t('authors.deleteUsedDesc', { count: deleteTarget.illustrationCount }) }}
          </template>
          <template v-else>
            {{ t('authors.deleteUnusedDesc') }}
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
import type { AuthorListItemDto } from '~/types/api'
import { formatDate } from '~/utils/format'

const { t } = useI18n()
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
const saving = ref(false)
const deleting = ref(false)
const brokenAvatars = reactive<Record<string, boolean>>({})

const query = computed(() => {
  const q: Record<string, unknown> = { page: page.value, pageSize }
  if (search.value) q.search = search.value
  return q
})

const { data, pending, error, refresh } = useLazyFetch<{ items: AuthorListItemDto[]; totalItems: number; totalPages: number }>('/api/authors', { query })

const cols = computed(() => [
  { accessorKey: 'name', header: t('authors.cols.author'), cell: 'name-cell' },
  { accessorKey: 'descriptionLabel', header: t('authors.cols.description') },
  { accessorKey: 'illustrationCount', header: t('authors.cols.illustrations') },
  { accessorKey: 'updatedAtLabel', header: t('authors.cols.updated') },
  { accessorKey: 'actions', header: t('common.actions'), cell: 'actions-cell' },
])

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
    formError.value = t('authors.nameRequired')
    return
  }

  saving.value = true
  try {
    const body = {
      name: form.name.trim(),
      description: form.description.trim() || null,
      avatarPath: form.avatarPath.trim() || null,
    }

    if (editingId.value) {
      await put(`/api/authors/${editingId.value}`, body)
      toast.add({ title: t('authors.updatedToast'), color: 'success' })
    } else {
      await post('/api/authors', body)
      toast.add({ title: t('authors.createdToast'), color: 'success' })
    }

    formOpen.value = false
    refresh()
  } catch (error: any) {
    if (error.status === 409) {
      formError.value = error.data?.error || t('authors.duplicateName')
    }
  } finally {
    saving.value = false
  }
}

function confirmDelete(author: AuthorListItemDto) {
  deleteTarget.value = author
  deleteOpen.value = true
}

async function doDelete() {
  if (!deleteTarget.value) return
  deleting.value = true
  try {
    await del(`/api/authors/${deleteTarget.value.id}`)
    toast.add({ title: t('authors.deletedToast'), color: 'success' })
    deleteOpen.value = false
    refresh()
  } finally {
    deleting.value = false
  }
}

watchDebounced(search, () => {
  page.value = 1
}, { debounce: 300 })
</script>
