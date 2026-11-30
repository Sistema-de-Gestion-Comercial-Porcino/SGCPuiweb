# 30-11-2026 · Imagen de la web para publicarla (versión en línea).
# Dos etapas: se compila con el SDK y se corre solo con el runtime (más chica, sin compilador).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS compilar
WORKDIR /fuente
COPY global.json ./
COPY src/SGCP.Web/SGCP.Web.csproj src/SGCP.Web/
RUN dotnet restore src/SGCP.Web/SGCP.Web.csproj
COPY src/ src/
RUN dotnet publish src/SGCP.Web/SGCP.Web.csproj -c Release -o /publicado --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=compilar /publicado .
# Carpeta de las llaves de sesión: se monta un volumen acá para que un reinicio no cierre las sesiones.
RUN mkdir -p /datos/llaves && chown app:app /datos/llaves
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    ProteccionDatos__Carpeta=/datos/llaves
EXPOSE 8080
VOLUME /datos/llaves
# Usuario sin privilegios (ya viene en la imagen): un contenedor root deja archivos que nadie más puede leer.
USER app
ENTRYPOINT ["dotnet", "SGCP.Web.dll"]
