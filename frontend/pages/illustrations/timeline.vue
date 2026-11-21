<template>
  <div class="flat-page">
    <USkeleton class="h-16 rounded-lg" />
    <USkeleton class="h-[28rem] rounded-lg" />
  </div>
</template>

<script setup lang="ts">
const route = useRoute()

await navigateTo({
  path: '/illustrations',
  query: {
    ...route.query,
    view: 'timeline',
  },
}, { replace: true })
</script>
