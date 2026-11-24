<template>
  <div class="flex min-h-[72vh] items-center justify-center">
    <div class="flat-panel flex max-w-lg flex-col items-center gap-4 px-8 py-12 text-center">
      <div
        class="flex h-14 w-14 items-center justify-center rounded-xl text-white"
        style="background: var(--app-accent);"
      >
        <UIcon name="i-heroicons-exclamation-triangle" class="h-8 w-8" />
      </div>
      <div class="space-y-2">
        <p class="flat-kicker">{{ t('error.eyebrow') }}</p>
        <h1 class="text-3xl font-semibold tracking-tight" style="color: var(--app-ink);">{{ t('error.title') }}</h1>
        <p class="text-sm" style="color: var(--app-muted);">
          {{ t('error.noRoutePrefix') }} <code class="font-mono text-xs" style="color: var(--app-ink);">{{ route.fullPath }}</code>
        </p>
      </div>
      <div class="flex flex-wrap justify-center gap-2">
        <UButton :label="t('error.goBack')" color="neutral" variant="outline" @click="() => { router.back() }" />
        <UButton to="/" :label="t('error.backToDashboard')" color="primary" />
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
const route = useRoute()
const router = useRouter()
const { t } = useI18n()
</script>
