using Moq;
using ProdutosAPI.Models;
using ProdutosAPI.DTOs;
using System.Linq.Expressions;
using ProdutosAPI.Services;
using Microsoft.Extensions.Caching.Distributed;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using MassTransit;
using Contracts.Events;
using ProdutosAPI.Repositories.Interfaces;
using Microsoft.Extensions.Configuration;

namespace ProdutosAPITests.Services
{
    public class ProductServiceTests
    {
        private readonly Mock<IProductRepository> _mockRepo;
        private readonly Mock<IDistributedCache> _mockCache;
        private readonly Mock<ISendEndpoint> _mockSendEndpoint;
        private readonly Mock<ISendEndpointProvider> _mockSendEndpointProvider;
        private readonly Mock<ILogger<ProductService>>_logger;

        public ProductServiceTests()
        {
            _mockRepo = new Mock<IProductRepository>();
            _mockCache = new Mock<IDistributedCache>();

            _mockSendEndpoint = new Mock<ISendEndpoint>();
            _mockSendEndpointProvider = new Mock<ISendEndpointProvider>();

            _logger = new Mock<ILogger<ProductService>>();

            _mockSendEndpointProvider.Setup(x => x.GetSendEndpoint(It.IsAny<Uri>()))
                .ReturnsAsync(_mockSendEndpoint.Object);
        }

        private ProductService CreateService(bool cacheEnabled = false){
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>{
                    ["Cache:Enabled"] = cacheEnabled.ToString()
                })
                .Build();

            return new ProductService(_mockRepo.Object,
                        _mockCache.Object,
                        _logger.Object,
                        _mockSendEndpointProvider.Object, 
                        configuration
                    );
        }
        
        [Fact]
        public async Task GetByIdAsync_ShouldReturnDto_WhenProductExists() 
        {
            // Arrange - Preparação
            var service = CreateService();

            var product = new Product {Id = 1, Name = "Nescau", Price = 3.0m, Quantity = 1};

            // Serializa para Byte[] (como o Redis guarda de verdade)
            var json = JsonSerializer.Serialize(product);
            var bytes = Encoding.UTF8.GetBytes(json);

            //Simula que foi no bancno e retornou o produto
            _mockCache.Setup(r => r.GetAsync(
                "List_Products",
                It.IsAny<CancellationToken>()))
                .ReturnsAsync(bytes);

            _mockRepo.Setup(r => r.GetByFindAsync(It.IsAny<Expression<Func<Product, bool>>>(), It.IsAny<CancellationToken>())).ReturnsAsync(product);

            //Act - Ação/
            var produto = await service.GetByFindAsync(p => p.Id == 1);

            //Assert - Verificação
            Assert.NotNull(produto);

            // Confirmar se o método foi chamado
            _mockRepo.Verify(r => r.GetByFindAsync(It.IsAny<Expression<Func<Product, bool>>>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task GetByIdAsync_ShouldThrowException_WhenProductDoesNotExist() 
        {
            // Arrange
            var service = CreateService();

            //Configurar o simulado
            _mockRepo.Setup(r => r.GetByFindAsync(It.IsAny<Expression<Func<Product, bool>>>(), It.IsAny<CancellationToken>())).ReturnsAsync((Product?)null);

            //Act - Ação & Assert - Verificação
            await Assert.ThrowsAsync<KeyNotFoundException>(() => service.GetByFindAsync(p => p.Id == 99));

            // Confirmar se o método foi chamado
            _mockRepo.Verify(r => r.GetByFindAsync(It.IsAny<Expression<Func<Product, bool>>>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task GetAllAsync_ShouldReturnFromCache_WhenCacheExists()
        {

            //Arrange
            var service = CreateService(true);

            //Configurar o que dever se simulado
            var productsFake = new List<Product> {
                new Product { Id = 1, Name = "Nescau", Price = 2.0m, Quantity = 1 },
                new Product { Id = 2, Name = "Arroz", Price = 2.5m, Quantity = 2 }
            };

            // Serializa para Byte[] (como o Redis guarda de verdade)
            var json = JsonSerializer.Serialize(productsFake);
            var bytes = Encoding.UTF8.GetBytes(json);

            _mockCache.Setup(c => c.GetAsync(
            "List:Products",
            It.IsAny<CancellationToken>())).ReturnsAsync(bytes);

            var result = await service.GetAllAsync();

            //Assert
            Assert.NotNull(result);
            Assert.Equal("Nescau", result.First().Name);

            _mockRepo.Verify(r => r.GetAllAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task CreateAsync_ShouldReturnDto_WhenProductIsValid()
        {
            // Arrange
            var service = CreateService();

            //Configurar o que dever se simulado
            _mockRepo.Setup(r => r.CreateAsync(It.IsAny<Product>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new Product { Id = 1, Name = "Nescau", Quantity= 10, Price= 5.50m });

            var requestDto = new ProductDTO { Name = "Nescau", Quantity = 10, Price = 5.50m };

            //Act - Ação
            var produto = await service.CreateAsync(requestDto);

            // Assert - Verificação
            Assert.NotNull(produto);
            Assert.Equal("Nescau", produto.Name);

            // Confirmar se o método foi chamado
            _mockRepo.Verify(r => r.CreateAsync(It.IsAny<Product>(), It.IsAny<CancellationToken>()), Times.Once);

            _mockSendEndpoint.Verify(p => p.Send(It.IsAny<ProductCreatedEvent>(),
               It.IsAny<CancellationToken>()),Times.Once);
        }

        [Fact]
        public async Task CreateAsync_ShouldThrowException_WhenNameAlreadyExists()
        {
            // Arrange - Preparação
            var service = CreateService();

            var productExisting = new Product { Name = "Nescau", Price = 4.0m, Quantity = 2 };

            _mockRepo.Setup(r => r.GetByFindAsync(It.IsAny<Expression<Func<Product, bool>>>(), It.IsAny<CancellationToken>())).ReturnsAsync(productExisting);

            var requestDTO = new ProductDTO { Name = "Nescau", Price = 5.0m, Quantity = 3 };

            //Act - Ação
            var ex = await Assert.ThrowsAsync<ArgumentException>(() => service.CreateAsync(requestDTO));

            Assert.Equal("Já existe um produto com esse nome cadastrado", ex.Message);

            _mockRepo.Verify(r => r.GetByFindAsync(It.IsAny<Expression<Func<Product, bool>>>(), It.IsAny<CancellationToken>()), Times.Once);

            _mockRepo.Verify(r => r.CreateAsync(It.IsAny<Product>(), It.IsAny<CancellationToken>()), Times.Never);

            _mockSendEndpoint.Verify(p => p.Send(It.IsAny<ProductCreatedEvent>(),
               It.IsAny<CancellationToken>()), Times.Never);
        }
    }
}
