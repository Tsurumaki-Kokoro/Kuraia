<template>
  <section v-if="selectedCount" class="selection-bar">
    <div class="flex items-center gap-2">
      <UBadge color="primary" variant="solid" :label="t('gallery.selection.selected', { count: selectedCount })" />
      <UButton icon="i-heroicons-x-mark" :label="t('common.deselectAll')" color="neutral" variant="ghost" size="sm" @click="() => { emit('clear') }" />
    </div>
    <div class="selection-actions">
      <USelectMenu
        v-model="bulkTagIds"
        :items="tagOptions"
        value-key="value"
        multiple
        :search-input="{ placeholder: t('gallery.selection.searchTags') }"
        :placeholder="t('gallery.selection.tagsPlaceholder')"
        class="w-full sm:w-40"
      />
      <UButton icon="i-heroicons-tag" :label="t('gallery.selection.addTags')" color="neutral" variant="outline" size="sm" :disabled="!bulkTagIds.length || bulkBusy" @click="() => { emit('bulk', 'add-tags') }" />
      <USelectMenu
        v-model="bulkAuthorIds"
        :items="authorOptions"
        value-key="value"
        multiple
        :search-input="{ placeholder: t('gallery.selection.searchAuthors') }"
        :placeholder="t('gallery.selection.authorsPlaceholder')"
        class="w-full sm:w-44"
      />
      <UButton icon="i-heroicons-user-plus" :label="t('gallery.selection.addAuthors')" color="neutral" variant="outline" size="sm" :disabled="!bulkAuthorIds.length || bulkBusy" @click="() => { emit('bulk', 'add-authors') }" />
      <UButton icon="i-heroicons-star-solid" :label="t('gallery.selection.favorite')" color="neutral" variant="outline" size="sm" :loading="bulkBusy" @click="() => { emit('bulk', 'favorite') }" />
      <UButton icon="i-heroicons-star" :label="t('gallery.selection.unfavorite')" color="neutral" variant="outline" size="sm" :loading="bulkBusy" @click="() => { emit('bulk', 'unfavorite') }" />
      <UButton icon="i-heroicons-sparkles" :label="t('gallery.selection.autoTag')" color="primary" variant="soft" size="sm" :loading="bulkBusy" @click="() => { emit('autoTag') }" />
      <UButton icon="i-heroicons-cloud-arrow-down" :label="t('gallery.selection.pixivSync')" color="info" variant="soft" size="sm" :loading="bulkBusy" @click="() => { emit('pixivSync') }" />
      <UButton icon="i-heroicons-trash" :label="t('gallery.selection.trash')" color="error" variant="outline" size="sm" :loading="bulkBusy" @click="() => { emit('bulk', 'trash') }" />
    </div>
  </section>
</template>

<script setup lang="ts">
import type { BulkIllustrationAction } from '~/types/api'

interface SelectOption {
  label: string
  value: string
}

defineProps<{
  selectedCount: number
  bulkBusy: boolean
  tagOptions: SelectOption[]
  authorOptions: SelectOption[]
}>()

const emit = defineEmits<{
  clear: []
  bulk: [action: BulkIllustrationAction]
  autoTag: []
  pixivSync: []
}>()

const { t } = useI18n()

const bulkTagIds = defineModel<string[]>('bulkTagIds', { required: true })
const bulkAuthorIds = defineModel<string[]>('bulkAuthorIds', { required: true })
</script>
