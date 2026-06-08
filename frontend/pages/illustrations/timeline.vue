<template>
  <div class="flat-page">
    <PageHeader
      title="Timeline"
      eyebrow="Browse"
      description="A month-by-month visual stream of the archive, useful for spotting bursts of activity, favorites, and gaps in coverage."
    >
      <template #meta>
        <UBadge variant="soft" color="neutral" :label="monthLabel" />
        <UBadge variant="soft" color="neutral" :label="`${allItems.length} days loaded`" />
      </template>
    </PageHeader>

    <Panel title="Timeline view" eyebrow="Month" description="Navigate through months, filter the current slice, and open an illustration directly from its day group.">
      <template #actions>
        <div class="flat-toolbar">
          <UButton label="Previous month" color="neutral" variant="outline" @click="shiftMonth(-1)" />
          <UButton label="Next month" color="neutral" variant="outline" @click="shiftMonth(1)" />
          <UInput v-model="search" placeholder="Search current month" icon="i-heroicons-magnifying-glass" class="w-64" />
          <UButton
            :label="showFavorites ? 'Favorites only' : 'All items'"
            :color="showFavorites ? 'amber' : 'neutral'"
            :variant="showFavorites ? 'soft' : 'outline'"
            @click="showFavorites = !showFavorites"
          />
        </div>
      </template>

      <div v-if="pending" class="space-y-4">
        <USkeleton v-for="n in 4" :key="n" class="h-40 rounded-xl" />
      </div>

      <EmptyState
        v-else-if="!allItems.length"
        icon="i-heroicons-calendar-days"
        title="No timeline data for this month"
        description="Try moving to another month or broaden the current filter."
      />

      <div v-else class="space-y-4">
        <section
          v-for="day in allItems"
          :key="day.day"
          class="rounded-xl border border-neutral-200 bg-neutral-50 p-4"
        >
          <div class="mb-4 flex items-center justify-between gap-3">
            <div>
              <p class="flat-kicker">Day</p>
              <h3 class="text-lg font-semibold tracking-tight text-neutral-900">{{ day.day }}</h3>
            </div>
            <UBadge variant="soft" color="neutral" :label="`${day.list.length} items`" />
          </div>

          <div class="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-5 xl:grid-cols-7">
            <button
              v-for="item in day.list"
              :key="item.id"
              type="button"
              class="group overflow-hidden rounded-lg border border-neutral-200 bg-white text-left transition-colors hover:border-neutral-300"
              @click="navigateTo(`/illustrations/${item.id}`)"
            >
              <div class="relative aspect-square bg-neutral-200">
                <img
                  v-if="item.mainFile"
                  :src="`/api/images/${item.mainFile.id}/thumbnail`"
                  :alt="item.id"
                  class="h-full w-full object-cover"
                  loading="lazy"
                >
                <UIcon v-else name="i-heroicons-photo" class="absolute inset-0 m-auto h-8 w-8 text-neutral-400" />
                <UIcon
                  v-if="item.isFavorite"
                  name="i-heroicons-star-solid"
                  class="absolute right-2 top-2 h-4 w-4 text-amber-400"
                />
              </div>
              <div class="space-y-2 p-3">
                <div class="flex flex-wrap gap-1">
                  <UBadge
                    v-for="tag in item.tags.slice(0, 2)"
                    :key="tag.id"
                    :label="tag.name"
                    size="xs"
                    color="neutral"
                    variant="soft"
                  />
                  <UBadge v-if="item.tags.length > 2" :label="`+${item.tags.length - 2}`" size="xs" color="neutral" variant="soft" />
                </div>
              </div>
            </button>
          </div>
        </section>
      </div>
    </Panel>
  </div>
</template>

<script setup lang="ts">
import type { IllustrationTimelineResultDto, IllustrationQueryParams } from '~/types/api'
import { normalizeQuery, readQueryBoolean, readQueryNumber, readQueryString } from '~/utils/query'

const route = useRoute()
const router = useRouter()
const now = new Date()
const search = ref('')
const showFavorites = ref(false)
const cursor = ref(new Date(now.getFullYear(), now.getMonth(), 1))

const queryParams = computed<IllustrationQueryParams>(() => ({
  fromYear: cursor.value.getFullYear(),
  fromMonth: cursor.value.getMonth() + 1,
  search: search.value || undefined,
  isFavorite: showFavorites.value || undefined,
}))

const { data, pending } = useLazyFetch<IllustrationTimelineResultDto>('/api/illustrations/timeline', {
  query: queryParams,
  watch: [queryParams],
})

const allItems = computed(() => data.value?.result ?? [])
const monthLabel = computed(() =>
  new Intl.DateTimeFormat('en', { month: 'long', year: 'numeric' }).format(cursor.value),
)

function applyRouteQuery() {
  search.value = readQueryString(route.query.search)
  showFavorites.value = readQueryBoolean(route.query.isFavorite)
  cursor.value = new Date(
    readQueryNumber(route.query.fromYear, now.getFullYear()),
    readQueryNumber(route.query.fromMonth, now.getMonth() + 1, 1) - 1,
    1,
  )
}

function buildRouteQuery() {
  return {
    fromYear: String(cursor.value.getFullYear()),
    fromMonth: String(cursor.value.getMonth() + 1),
    ...(search.value ? { search: search.value } : {}),
    ...(showFavorites.value ? { isFavorite: 'true' } : {}),
  }
}

watch(() => route.query, applyRouteQuery, { immediate: true })

watch([cursor, search, showFavorites], () => {
  const nextQuery = buildRouteQuery()

  if (normalizeQuery(route.query) === normalizeQuery(nextQuery)) {
    return
  }

  router.replace({ query: nextQuery })
}, { deep: true })

function shiftMonth(delta: number) {
  const next = new Date(cursor.value)
  next.setMonth(next.getMonth() + delta)
  cursor.value = next
}
</script>
