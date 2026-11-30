FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
RUN install -d -o app -g app /data/attachments /home/app/.aspnet/DataProtection-Keys
COPY publish/ ./
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "QuanLyKho.Web.dll"]
