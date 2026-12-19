# The Linux environment that Panel.exe imports into WSL on Windows (`docker export` → panel-rootfs.tar.gz).
# Same app and terminal as the server install (host/), run with systemd instead of Docker:
#   /opt/panel/app      the app built from app/ (same layout as the upstream image's /app)
#   /opt/panel/host     terminal scripts (launch.sh, run-claude.sh, tududi, claude-hesap, status line)
#   /opt/panel/bin      setup / status / account / update scripts, ttyd
#   /opt/panel/node     Node.js
# Build from the repository root:  docker build -f distro/Dockerfile -t panel-distro .
ARG UBUNTU=ubuntu:24.04

FROM ${UBUNTU} AS tools
RUN apt-get update && apt-get install -y --no-install-recommends ca-certificates curl xz-utils \
 && rm -rf /var/lib/apt/lists/*
ARG NODE_VERSION=22.24.0
ARG NODE_SHA256=d97f6cf3dcda8aac8401ffc168b0e6b6debb387a10816752e40e4bc88de33fa2
ARG TTYD_SHA256=8a217c968aba172e0dbf3f34447218dc015bc4d5e59bf51db2f2cd12b7be4f55
RUN mkdir -p /out/opt/panel/node /out/opt/panel/bin \
 && curl -fsSL -o /tmp/node.tar.xz "https://nodejs.org/dist/v${NODE_VERSION}/node-v${NODE_VERSION}-linux-x64.tar.xz" \
 && echo "${NODE_SHA256}  /tmp/node.tar.xz" | sha256sum -c - \
 && tar -xJf /tmp/node.tar.xz -C /out/opt/panel/node --strip-components=1 \
 && rm -rf /tmp/node.tar.xz /out/opt/panel/node/include /out/opt/panel/node/share \
 && curl -fsSL -o /out/opt/panel/bin/ttyd https://github.com/tsl0922/ttyd/releases/download/1.7.7/ttyd.x86_64 \
 && echo "${TTYD_SHA256}  /out/opt/panel/bin/ttyd" | sha256sum -c - \
 && chmod 755 /out/opt/panel/bin/ttyd

FROM ${UBUNTU} AS build
RUN apt-get update && apt-get install -y --no-install-recommends ca-certificates python3 make g++ \
 && rm -rf /var/lib/apt/lists/*
COPY --from=tools /out/opt/panel/node /opt/panel/node
ENV PATH=/opt/panel/node/bin:$PATH
RUN npm install -g npm@11.6.4
WORKDIR /src
COPY app/package.json app/package-lock.json ./
RUN npm install --no-audit --no-fund
COPY app/ ./
RUN NODE_ENV=production npm run frontend:build
# Production tree like the upstream image; sequelize-cli is kept so start-up migrations run offline.
WORKDIR /opt/panel/app
RUN cp /src/package.json /src/package-lock.json ./ \
 && node -e "const f='package.json',p=require('./'+f);p.dependencies['sequelize-cli']=p.devDependencies['sequelize-cli'];require('fs').writeFileSync(f,JSON.stringify(p,null,2))" \
 && npm install --omit=dev --no-audit --no-fund \
 && npm cache clean --force \
 && find node_modules -type f \( -name '*.md' -o -name '*.ts' -o -name '*.map' -o -name 'CHANGELOG*' -o -name 'README*' \) -delete \
 && cp -a /src/backend ./backend && rm -rf backend/dist backend/tests \
 && cp -a /src/dist backend/dist \
 && cp /src/public/favicon* /src/public/manifest.json backend/dist/ \
 && cp -a /src/public/locales backend/dist/locales \
 && chmod 755 backend/cmd/start.sh

FROM ${UBUNTU}
ENV DEBIAN_FRONTEND=noninteractive
RUN apt-get update && apt-get install -y --no-install-recommends \
      systemd systemd-sysv dbus ca-certificates curl git tmux python3 sqlite3 tzdata \
      less nano unzip xz-utils openssh-client procps iproute2 bash-completion ripgrep file \
 && rm -rf /var/lib/apt/lists/* \
 && (userdel -r ubuntu 2>/dev/null || true) \
 && useradd -m -u 1000 -s /bin/bash panel \
 && echo 'LANG=C.UTF-8' > /etc/default/locale \
 && systemctl mask systemd-networkd-wait-online.service getty@tty1.service console-getty.service >/dev/null 2>&1 || true
COPY --from=tools /out/opt/panel /opt/panel
COPY --from=build /opt/panel/app /opt/panel/app
COPY host/terminal /opt/panel/host/terminal
COPY host/tmux.conf host/backup.sh host/common.sh host/first-account.py host/terminal-account.py /opt/panel/host/
COPY distro/rootfs/ /
COPY VERSION /opt/panel/VERSION
RUN install -m 644 /opt/panel/etc/wsl.conf /etc/wsl.conf \
 && chmod 755 /opt/panel/bin/*.sh /opt/panel/host/*.sh /opt/panel/host/terminal/*.sh /opt/panel/host/terminal/*.py \
 && chmod 644 /opt/panel/bin/common.sh \
 && chown -R panel:panel /opt/panel/app /home/panel
