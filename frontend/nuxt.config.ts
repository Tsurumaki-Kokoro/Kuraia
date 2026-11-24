export default defineNuxtConfig({
  ssr: false,
  css: ['~/assets/css/main.css'],

  modules: [
    '@nuxt/ui',
    '@pinia/nuxt',
    '@vueuse/nuxt',
    '@nuxtjs/i18n',
  ],

  i18n: {
    strategy: 'no_prefix',
    defaultLocale: 'en',
    langDir: 'locales',
    locales: [
      { code: 'en', language: 'en-US', name: 'English', file: 'en.json' },
      { code: 'ja', language: 'ja-JP', name: '日本語', file: 'ja.json' },
      { code: 'zh-CN', language: 'zh-CN', name: '简体中文', file: 'zh-CN.json' },
    ],
    detectBrowserLanguage: {
      useCookie: true,
      cookieKey: 'im_locale',
      fallbackLocale: 'en',
      alwaysRedirect: false,
    },
  },

  components: [
    {
      path: '~/components',
      pathPrefix: false,
    },
  ],

  vite: {
    server: {
      proxy: {
        '/api': {
          target: 'http://localhost:5194',
          changeOrigin: true,
        },
        '/health': {
          target: 'http://localhost:5194',
          changeOrigin: true,
        },
      },
    },
  },

  fonts: {
    provider: 'bunny'
  },

  typescript: {
    strict: true,
  },

  app: {
    head: {
      title: 'Illustration Manager',
      meta: [
        { name: 'viewport', content: 'width=device-width, initial-scale=1' },
      ],
      link: [
        {
          rel: 'preconnect',
          href: 'https://fonts.googleapis.com',
        },
        {
          rel: 'preconnect',
          href: 'https://fonts.gstatic.com',
          crossorigin: '',
        },
        {
          rel: 'stylesheet',
          href: 'https://fonts.googleapis.com/css2?family=IBM+Plex+Mono:wght@400;500&family=IBM+Plex+Sans:wght@400;500;600;700&display=swap',
        },
      ],
    },
  },

  compatibilityDate: '2025-04-01',
})
