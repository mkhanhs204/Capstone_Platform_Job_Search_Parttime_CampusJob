FROM node:22-alpine

WORKDIR /app

# Cài đặt dependencies trước để tận dụng Docker layer cache
COPY package.json package-lock.json ./
RUN npm ci

COPY . .

EXPOSE 8443

ENV PORT=8443
ENV CHOKIDAR_USEPOLLING=true

CMD ["npm", "run", "dev", "--", "--host", "0.0.0.0", "--port", "8443"]
