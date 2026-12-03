FROM node:20-alpine

WORKDIR /app

COPY package*.json ./
RUN npm ci --omit=dev

COPY server.js ./

RUN mkdir -p /app/auth_info

ENV PORT=3005
EXPOSE 3005

CMD ["node", "server.js"]
