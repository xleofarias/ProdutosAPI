# Etapa 1 - Build
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copia apenas arquivos necessários para cache
COPY Directory.Packages.props .

COPY ./Produtos.ProdutosAPI/ProdutosAPI.csproj ./Produtos.ProdutosAPI/
COPY ./Produtos.Contracts/Contracts.csproj ./Produtos.Contracts/

COPY ./Produtos.ProdutosAPI/packages.lock.json ./Produtos.ProdutosAPI/
COPY ./Produtos.Contracts/packages.lock.json ./Produtos.Contracts/

RUN dotnet restore ./Produtos.ProdutosAPI/ProdutosAPI.csproj --locked-mode

# Copia tudo pro container
COPY . .

# Vai até a pasta onde está o .csproj
WORKDIR /src/

RUN dotnet publish ./Produtos.ProdutosAPI/ProdutosAPI.csproj -c Release -o /app/out --no-restore

# Etapa 2 - Runtime (imagem leve)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Copia apenas os arquivos publicados da etapa anterior
COPY --from=build /app/out .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "ProdutosAPI.dll"]
