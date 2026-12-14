<h1 align="center"><strong>Conflux</strong></h1>

<p align="center">
  <em>A real-time chat app for communities  servers, channels, DMs, voice and much more.</em>
</p>

<p align="center">
  <a href="<CI workflow URL>">
    <img alt="CI" src="https://img.shields.io/github/actions/workflow/status/RealityProgrammer/Conflux2/.github/workflows/workflow.yml?branch=main"/>
  </a>

  <a href="LICENSE">
    <img alt="License" src="https://img.shields.io/github/license/RealityProgrammer/Conflux2"/>
  </a>

  <img alt="PRs welcome" src="https://img.shields.io/badge/PRs-welcome-brightgreen"/>
</p>

---

## Overview

<strong>Conflux</strong> is an open-source, real-time chat platform inspired by Discord. It supports community servers, texting channel, direct messaging, presence status and voice calling. The whole thing is built using React frontend with ASP.NET Core backend, with realtime support using SignalR.

Project status: v0.0.1-alpha (2026-12-14).

---

## Features

- Realtime Messaging: Instant message delivery using SignalR and WebSocket, has typing indicator, mentioning notification and media attachments.
- Community Server: Public server for a large group of friends, with channel category, and voice channel coming soon.
- Authentication: Email-based authentication with JWT.
- Role & Permission: Permission-based access control allow for fine-tuned access control for community server.
- RichText Support: Messaging with Quote-block, Code-block, Timestamp, Table, List, Bold, Italic, Underline, etc...
- Presence: Presence status is a work in progress, but it works.
- Message interaction: Message searching, pinning, reactions, replying, etc...
- Responsive: Currently only work best on computer for now, mobile responsiveness will come later.
- Emoji: Spice up your messages with Emoji. Supports both Unicode emoji and server created Emojis.

---

## Tech Stack

| Layer | Technology |
|-|-|
| Frontend | React 18 + Vite + TypeScript + TailwindCSS |
| State/Data | Zustand, React-query |
| Backend | ASP.NET Core |
| Realtime | SignalR |
| Voice/Video | WebRTC |
| Database | PostgreSQL + pgvector |
| Cache/PubSub | Valkey (Redis compatible) |
| Storage | Garage S3 |
| Auth | JWT with Refresh Token |
| Infrastructure | Docker, Github Actions, AWS |

---

## Project Structure

```
.
├── garage
└── src
    ├── apphost             # Aspire project used to build docker-compose.yaml
    ├── backend             # ASP.NET Core backend project
    │   ├── Conflux.Application         # Application/Use Cases layer
    │   ├── Conflux.Domain              # Domain layer
    │   ├── Conflux.Infrastructure      # Infrastructure layer
    │   ├── Conflux.IntegrationTests    # Integration Tests
    │   ├── Conflux.TestCommon          # Shared test API
    │   ├── Conflux.UnitTests           # Unit Tests
    │   └── Conflux.WebApi              # API layer
    └── frontend            # React frontend project
```

<em>Tree structure generated and trimmed by using this command:</em>

```bash
tree -I "bin" -I "obj" -I "node_modules" -I "dist" -I "aspire-output" -d
```
---

## Getting Started

### Prerequisites

- Node.js 26 and beyond (Developed using v26.12.1).
- npm 11 (Developed using v11.20.0)
- Docker (optional for Postgres and Valkey containers, should be fine if you install those on the machine. Developed using v29.10.2).
- Postgres >= 18 (if not using Docker. Developed using v18.7).
- Valkey/Redis (if not using Docker).

### Installation

For frontend (It is recommended to use your IDE instead of this):

```bash
# Cloning the repository
git clone https://github.com/RealityProgrammer/Conflux2.git

# Access the frontend project
cd Conflux2/src/frontend/

# Install dependencies
npm install

# Start the development server
npm run dev
```

For backend, your IDE should be able to run the Conflux.WebApi project, but additional configuration is needed (see Environment variables section).

### Environment Variables

Environment variables are configured inside Conflux.WebApi project directory. Inside should have a file .env.example and appsettings.json. Duplicate the .env.example file, rename into .env, and you can start editing the environment variables.

| Variables | Description | Remarks | Example |
|-|-|-|-|
| ConnectionStrings__Database | Database connection string. |  | Host=localhost;Port=5432;Database=conflux;Username=postgres;Password=...;Include Error Detail=true;Pooling=true; |
| ConnectionStrings__Valkey | Valkey connection string. | | localhost:6379,abortConnect=false,password=...|
| JWT__Secret | JWT secret.| Must be at least 256bit, the more the better. | |
| JWT__RefreshTokenSecret | JWT refresh token secret.| Must be at least 256bit, the more the better. | |
| JWT__Issuer | JWT token issuer.| | https://random_website_url_of_yours.com |
| JWT__Audience | JWT audience.| | https://random_website_url_of_yours.com |
| S3__Endpoint | S3 object storage endpoint.| | |
| S3__PreSignEndpoint | S3 object access pre-sign endpoint. | | |
| S3__AccessKey | S3 storage access key.| | |
| S3__SecretKey | S3 storage secret key. | | |
| S3__Region    | S3 storage region.| | us-east-1|
| S3__BucketName| S3 storage bucket name.| | conflux-media|
| Mail__ServerHost | Mail server host address.| | |
| Mail__ServerPort | Mail server host port.| | |
| Mail__SenderName | Mail sender name.| | Conflux|
| Mail__SenderEmail | Mail sender email.| | |
| Mail__Password | Mail sender password.| | |
| Frontend__Origin | Origin of frontend.| Required to have CORS working correctly. | |
| Auth__AccessTokenDuration | Time to live of JWT access token. | Must be short, value in seconds. | 300 |
| Auth__RefreshTokenDuration | Time to live of JWT refresh token. | Value in seconds. | 604800 |
| Media__MaxAvatarSize | Maximum image size of Avatar. | Value in byte. | 4194304 |
| Media__MaxBannerSize | Maximum image size of Banner. | Value in byte. | 5242880 |
| Media__MaxMessageAttachmentSize | Maximum size of individual message attachment. | Value in byte. | 5242880 |
| Media__MaxEmojiSize | Maximum size of emoji image size. | Value in byte. | 262144 |

--- 

## Next Roadmaps

- Server voice channel.
- Replace mesh architecture to something else to better support multiple members voice chatting.
- Per-channel permissions.
- Private server.
- Public server search.
- Mobile responsiveness.
- More unit and integration tests.

... and more to come.

---

## Contributing

Contributions are welcome! You are advised to work on separate branch first and then create Pull Request.

```bash
git checkout -b feat/your-feature
# ...make changes, add tests...
git commit -m "<work>(<scope>): something changed"
git push origin feat/your-feature
```

Please run `npm run build` before create Pull Request.

---

## License

Distributed under the MIT License. See [LICENSE](LICENSE) for details.

---

## Acknowledgements

- Inspired by [Discord](https://discord.com) and [Stoat](https://stoat.chat) (also formerly known as Revolt).
- Icons by Bootstrap, FontAwesome, Lucide.
- Thanks to everyone contributing to dependencies used by Conflux.

<p align="center">
  Built by hand by <a href="https://github.com/RealityProgrammer">Caxivitual</a>.
</p>