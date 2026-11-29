<div align="center">
  <img src="frontend/public/favicon.svg" alt="Kuraia Logo" width="72" />
  <h1>Kuraia</h1>
  <p>面向个人、NAS 与 Docker 环境的自托管本地插画管理系统</p>
</div>

## 主要功能

- **多图库存储管理**：统一挂载媒体根目录，按需创建与管理多个图库目录
- **画廊与时间线浏览**：支持标签/作者筛选、重复图排查与回收站管理
- **自动打标（ONNX）**：支持独立 GPU（CUDA 11.8）与 CPU 推理服务自动识别作品标签
- **Pixiv 元数据同步**：自动解析作品 ID 并同步标题、标签、作者信息与头像
- **多语言与主题**：内置简体中文、English、日本語界面及浅色/深色模式

## 快速部署（Docker）

1. 复制环境变量模板并按需修改（至少设置 `POSTGRES_PASSWORD`、`MEDIA_ROOT`、`APP_DATA_ROOT`、`PIXAI_MODEL_DIR`）：

   ```bash
   cp .env.example .env
   ```

2. 启动服务：

   - **使用 GHCR 预构建镜像（推荐）**：
     无 GPU 主机可在 `.env` 中设置 `TAGGER_VARIANT=cpu`（默认 `gpu`）。

     ```bash
     docker compose -f docker-compose.ghcr.yml pull
     docker compose -f docker-compose.ghcr.yml up -d
     ```

   - **从源码构建**：

     ```bash
     docker compose up -d --build
     ```

   - **按需叠加 Ollama 服务（可选）**：

     ```bash
     docker compose -f docker-compose.ghcr.yml -f docker-compose.ollama.yml up -d
     ```

3. 访问地址：
   - Web 界面：`http://localhost:3000`
   - 后端 API：`http://localhost:5194`（健康检查 `/health`，OpenAPI `/openapi/v1.json`）

## 本地开发

**环境要求**：.NET 10 SDK、Node.js 22+、PostgreSQL 16（如需本地运行独立打标服务，另需 Python 3.11+）。

```bash
# 1. 初始化数据库并启动后端（http://localhost:5194）
dotnet ef database update --project backend/Kuraia.Backend.csproj
dotnet run --project backend/Kuraia.Backend.csproj

# 2. 启动前端开发服务器（http://localhost:3000，自动代理 /api 与 /health）
cd frontend
npm install
npm run dev
```

## 项目结构

```text
backend/    ASP.NET Core 10 后端服务
frontend/   Nuxt 3 前端应用
tagger/     PixAI ONNX 自动打标推理服务（GPU / CPU）
PixivApi/   Pixiv App API v1 客户端库
```
