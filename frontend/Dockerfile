# CI(frontend-verify)가 만든 dist/ 만 얹는다. 로컬에서 직접 만들려면 먼저 npm run build 를 실행한다.
FROM nginx:1.27-alpine
COPY nginx/default.conf /etc/nginx/conf.d/default.conf
COPY dist/ /usr/share/nginx/html/
EXPOSE 80
