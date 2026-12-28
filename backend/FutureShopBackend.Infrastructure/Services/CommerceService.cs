using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Application.DTO.Commerce;
using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FutureShopBackend.Infrastructure.Services;

/// <summary>
/// Implements persistent server-side shopping cart (with automatic seller grouping and total cost calculation),
/// buyer wishlist with price-drop tracking, and order checkout from the cart.
/// </summary>
public sealed class CommerceService(
    AppDbContext db,
    ICurrentUserService currentUser) : ICartService, IWishlistService, IOrderService
{
    // ─────────────────────── ICartService ───────────────────────

    /// <summary>
    /// Retrieves the authenticated buyer's persistent shopping cart grouped by sellers with calculated subtotals and grand total.
    /// </summary>
    public async Task<CartResponse> GetMyCartAsync(CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();
        currentUser.EnsureOwner(userId);

        // Fetch all active cart items and their seller/product details in a single projected query (no N+1).
        var rawItems = await db.CartItems
            .AsNoTracking()
            .Where(ci => ci.Cart.UserId == userId && !ci.Product.IsDeleted)
            .OrderBy(ci => ci.Product.SellerId)
            .ThenBy(ci => ci.Id)
            .Select(ci => new
            {
                ci.ProductId,
                ci.Quantity,
                ProductTitle = ci.Product.Title,
                UnitPrice = ci.Product.Price,
                AvailableStock = ci.Product.StockQuantity,
                IsMarketplace = ci.Product.IsMarketplace,
                ImageUrl = ci.Product.Images
                    .OrderBy(img => img.SortOrder)
                    .Select(img => img.FilePath)
                    .FirstOrDefault(),
                SellerId = ci.Product.Seller.Id,
                SellerFullName = ci.Product.Seller.FullName,
                SellerCompanyName = ci.Product.Seller.CompanyName,
                SellerRoleId = ci.Product.Seller.RoleId,
                SellerAccountType = ci.Product.Seller.SellerType,
                SellerVerificationStatus = ci.Product.Seller.VerificationStatus
            })
            .ToListAsync(cancellationToken);

        // Group items by seller and compute per-seller subtotals and overall cart totals.
        var sellerGroups = rawItems
            .GroupBy(i => i.SellerId)
            .Select(group =>
            {
                var first = group.First();
                var items = group.Select(i => new CartItemDto
                {
                    ProductId = i.ProductId,
                    ProductTitle = i.ProductTitle,
                    ProductSlug = GenerateSlug(i.ProductTitle, i.ProductId),
                    ImageUrl = i.ImageUrl,
                    UnitPriceUah = i.UnitPrice,
                    Quantity = i.Quantity,
                    AvailableStock = i.AvailableStock
                }).ToList();

                return new CartSellerGroupDto
                {
                    SellerId = first.SellerId,
                    SellerDisplayName = ResolveSellerDisplayName(
                        first.IsMarketplace,
                        first.SellerRoleId,
                        first.SellerCompanyName,
                        first.SellerFullName),
                    SellerType = ResolveSellerType(
                        first.IsMarketplace,
                        first.SellerRoleId,
                        first.SellerAccountType),
                    IsVerifiedSeller = first.IsMarketplace ||
                        first.SellerRoleId == 1 ||
                        first.SellerVerificationStatus == VerificationStatus.Approved,
                    Items = items,
                    GroupSubtotalUah = items.Sum(x => x.LineTotalUah)
                };
            })
            .ToList();

        return new CartResponse
        {
            SellerGroups = sellerGroups,
            TotalItemsCount = sellerGroups.Sum(g => g.Items.Sum(i => i.Quantity)),
            TotalAmountUah = sellerGroups.Sum(g => g.GroupSubtotalUah)
        };
    }

    /// <summary>
    /// Adds a product to the authenticated buyer's persistent shopping cart or increments its quantity.
    /// </summary>
    public async Task<CartResponse> AddItemAsync(
        AddCartItemRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();
        currentUser.EnsureOwner(userId);

        if (request.Quantity <= 0)
        {
            throw new BadRequestException("Quantity must be at least 1.", "INVALID_QUANTITY");
        }

        var product = await db.Products
            .AsNoTracking()
            .Where(p => p.Id == request.ProductId && !p.IsDeleted)
            .Select(p => new { p.Id, p.SellerId, p.StockQuantity })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Product with ID {request.ProductId} was not found.");

        if (product.SellerId == userId)
        {
            throw new BadRequestException(
                "You cannot add your own product listing to the shopping cart.",
                "SELF_PURCHASE_FORBIDDEN");
        }

        if (product.StockQuantity <= 0)
        {
            throw new BadRequestException("This product is currently out of stock.", "OUT_OF_STOCK");
        }

        var cart = await db.Carts
            .Include(c => c.Items)
            .FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);

        if (cart is null)
        {
            cart = new Cart { UserId = userId };
            db.Carts.Add(cart);
        }

        var existingItem = cart.Items.FirstOrDefault(i => i.ProductId == product.Id);
        var targetQuantity = (existingItem?.Quantity ?? 0) + request.Quantity;

        if (targetQuantity > product.StockQuantity)
        {
            throw new BadRequestException(
                $"Requested quantity ({targetQuantity}) exceeds available stock ({product.StockQuantity}).",
                "INSUFFICIENT_STOCK");
        }

        if (existingItem is not null)
        {
            existingItem.Quantity = targetQuantity;
        }
        else
        {
            cart.Items.Add(new CartItem
            {
                ProductId = product.Id,
                Quantity = request.Quantity
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        return await GetMyCartAsync(cancellationToken);
    }

    /// <summary>
    /// Updates the quantity of a specific product inside the authenticated buyer's shopping cart.
    /// </summary>
    public async Task<CartResponse> UpdateItemQuantityAsync(
        int productId,
        UpdateCartItemQuantityRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();
        currentUser.EnsureOwner(userId);

        if (request.Quantity <= 0)
        {
            throw new BadRequestException("Quantity must be at least 1.", "INVALID_QUANTITY");
        }

        var cartItem = await db.CartItems
            .Include(ci => ci.Product)
            .FirstOrDefaultAsync(ci => ci.Cart.UserId == userId && ci.ProductId == productId, cancellationToken)
            ?? throw new NotFoundException($"Product with ID {productId} was not found in your cart.");

        if (cartItem.Product.IsDeleted || cartItem.Product.StockQuantity < request.Quantity)
        {
            throw new BadRequestException(
                $"Requested quantity ({request.Quantity}) exceeds available stock ({cartItem.Product.StockQuantity}).",
                "INSUFFICIENT_STOCK");
        }

        cartItem.Quantity = request.Quantity;
        await db.SaveChangesAsync(cancellationToken);

        return await GetMyCartAsync(cancellationToken);
    }

    /// <summary>
    /// Removes a specific product from the authenticated buyer's shopping cart.
    /// </summary>
    public async Task<CartResponse> RemoveItemAsync(
        int productId,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();
        currentUser.EnsureOwner(userId);

        var cartItem = await db.CartItems
            .FirstOrDefaultAsync(ci => ci.Cart.UserId == userId && ci.ProductId == productId, cancellationToken)
            ?? throw new NotFoundException($"Product with ID {productId} was not found in your cart.");

        db.CartItems.Remove(cartItem);
        await db.SaveChangesAsync(cancellationToken);

        return await GetMyCartAsync(cancellationToken);
    }

    /// <summary>
    /// Clears all items from the authenticated buyer's shopping cart.
    /// </summary>
    public async Task ClearCartAsync(CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();
        currentUser.EnsureOwner(userId);

        var items = await db.CartItems
            .Where(ci => ci.Cart.UserId == userId)
            .ToListAsync(cancellationToken);

        if (items.Count > 0)
        {
            db.CartItems.RemoveRange(items);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    // ─────────────────────── IWishlistService ───────────────────────

    /// <summary>
    /// Retrieves the authenticated buyer's saved wishlist items with price-drop tracking.
    /// </summary>
    public async Task<PagedResponse<WishlistItemDto>> GetMyWishlistAsync(
        PaginationQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();
        currentUser.EnsureOwner(userId);

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var baseQuery = db.Wishlists
            .AsNoTracking()
            .Where(w => w.UserId == userId && !w.Product.IsDeleted)
            .OrderByDescending(w => w.CreatedAt)
            .ThenByDescending(w => w.Id);

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var rawItems = await baseQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(w => new
            {
                w.ProductId,
                w.PriceAtAddition,
                w.TrackPriceDrop,
                w.CreatedAt,
                ProductTitle = w.Product.Title,
                PrimaryImageUrl = w.Product.Images
                    .OrderBy(i => i.SortOrder)
                    .Select(i => i.FilePath)
                    .FirstOrDefault(),
                CurrentPrice = w.Product.Price,
                Condition = w.Product.Condition,
                IsMarketplace = w.Product.IsMarketplace,
                StockQuantity = w.Product.StockQuantity,
                ProductRating = w.Product.Rating,
                ReviewsCount = w.Product.ReviewsCount,
                CategoryId = w.Product.CategoryId,
                CategoryName = w.Product.Category.Name,
                SellerId = w.Product.Seller.Id,
                SellerFullName = w.Product.Seller.FullName,
                SellerCompanyName = w.Product.Seller.CompanyName,
                SellerRoleId = w.Product.Seller.RoleId,
                SellerAccountType = w.Product.Seller.SellerType,
                SellerVerificationStatus = w.Product.Seller.VerificationStatus,
                SellerRating = w.Product.Seller.Rating,
                SellerReviewsCount = db.Reviews.Count(r =>
                    r.SellerId == w.Product.Seller.Id || (r.Product != null && r.Product.SellerId == w.Product.Seller.Id))
            })
            .ToListAsync(cancellationToken);

        var items = rawItems.Select(w => new WishlistItemDto
        {
            ProductId = w.ProductId,
            PriceAtAdditionUah = w.PriceAtAddition > 0 ? w.PriceAtAddition : w.CurrentPrice,
            CurrentPriceUah = w.CurrentPrice,
            TrackPriceDrop = w.TrackPriceDrop,
            AddedAt = new DateTimeOffset(DateTime.SpecifyKind(w.CreatedAt, DateTimeKind.Utc)),
            Product = new ProductCardDto
            {
                Id = w.ProductId,
                Title = w.ProductTitle,
                Slug = ServiceHelpers.GenerateSlug(w.ProductTitle, w.ProductId),
                PrimaryImageUrl = w.PrimaryImageUrl,
                PriceUah = w.CurrentPrice,
                Condition = w.Condition,
                IsMarketplace = w.IsMarketplace || w.SellerRoleId == 1,
                IsInStock = w.StockQuantity > 0,
                StockQuantity = w.StockQuantity,
                Rating = (double)w.ProductRating,
                ReviewsCount = w.ReviewsCount,
                CategoryId = w.CategoryId,
                CategoryName = w.CategoryName,
                Seller = new ProductSellerSummaryDto
                {
                    Id = w.SellerId,
                    DisplayName = ServiceHelpers.ResolveSellerDisplayName(w.IsMarketplace, w.SellerRoleId, w.SellerCompanyName, w.SellerFullName),
                    SellerType = ServiceHelpers.ResolveSellerType(w.IsMarketplace, w.SellerRoleId, w.SellerAccountType),
                    IsVerifiedSeller = w.IsMarketplace || w.SellerRoleId == 1 || w.SellerVerificationStatus == VerificationStatus.Approved,
                    Rating = (double)w.SellerRating,
                    ReviewsCount = w.SellerReviewsCount
                }
            }
        }).ToList();

        return new PagedResponse<WishlistItemDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    /// <summary>
    /// Saves a product to the authenticated buyer's wishlist, records its price at addition,
    /// and configures whether price-drop notifications are enabled.
    /// </summary>
    public async Task<WishlistItemDto> AddToWishlistAsync(
        int productId,
        bool trackPriceDrop = true,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();
        currentUser.EnsureOwner(userId);

        var product = await db.Products
            .AsNoTracking()
            .Where(p => p.Id == productId && !p.IsDeleted)
            .Include(p => p.Category)
            .Include(p => p.Seller)
            .Include(p => p.Images)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Product with ID {productId} was not found.");

        var existing = await db.Wishlists
            .FirstOrDefaultAsync(w => w.UserId == userId && w.ProductId == productId, cancellationToken);

        if (existing is null)
        {
            existing = new WishlistItem
            {
                UserId = userId,
                ProductId = productId,
                PriceAtAddition = product.Price,
                TrackPriceDrop = trackPriceDrop,
                CreatedAt = DateTime.UtcNow
            };
            db.Wishlists.Add(existing);
            await db.SaveChangesAsync(cancellationToken);
        }
        else if (existing.TrackPriceDrop != trackPriceDrop)
        {
            existing.TrackPriceDrop = trackPriceDrop;
            await db.SaveChangesAsync(cancellationToken);
        }

        return await BuildWishlistItemDtoAsync(product, existing, cancellationToken);
    }

    /// <summary>
    /// Enables or disables price-drop notifications for a product already saved in the buyer's wishlist.
    /// </summary>
    public async Task<WishlistItemDto> UpdateWishlistTrackingAsync(
        int productId,
        bool trackPriceDrop,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();
        currentUser.EnsureOwner(userId);

        var wishlistItem = await db.Wishlists
            .FirstOrDefaultAsync(w => w.UserId == userId && w.ProductId == productId, cancellationToken)
            ?? throw new NotFoundException($"Product with ID {productId} was not found in your wishlist.");

        var product = await db.Products
            .AsNoTracking()
            .Where(p => p.Id == productId && !p.IsDeleted)
            .Include(p => p.Category)
            .Include(p => p.Seller)
            .Include(p => p.Images)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Product with ID {productId} was not found.");

        wishlistItem.TrackPriceDrop = trackPriceDrop;
        await db.SaveChangesAsync(cancellationToken);

        return await BuildWishlistItemDtoAsync(product, wishlistItem, cancellationToken);
    }

    private async Task<WishlistItemDto> BuildWishlistItemDtoAsync(
        Product product,
        WishlistItem wishlistItem,
        CancellationToken cancellationToken)
    {
        var sellerReviewsCount = await db.Reviews
            .AsNoTracking()
            .CountAsync(r => r.SellerId == product.Seller.Id || (r.Product != null && r.Product.SellerId == product.Seller.Id), cancellationToken);

        return new WishlistItemDto
        {
            ProductId = product.Id,
            PriceAtAdditionUah = wishlistItem.PriceAtAddition > 0 ? wishlistItem.PriceAtAddition : product.Price,
            CurrentPriceUah = product.Price,
            TrackPriceDrop = wishlistItem.TrackPriceDrop,
            AddedAt = new DateTimeOffset(DateTime.SpecifyKind(wishlistItem.CreatedAt, DateTimeKind.Utc)),
            Product = new ProductCardDto
            {
                Id = product.Id,
                Title = product.Title,
                Slug = ServiceHelpers.GenerateSlug(product.Title, product.Id),
                PrimaryImageUrl = product.Images.OrderBy(i => i.SortOrder).Select(i => i.FilePath).FirstOrDefault(),
                PriceUah = product.Price,
                Condition = product.Condition,
                IsMarketplace = product.IsMarketplace || product.Seller.RoleId == 1,
                IsInStock = product.StockQuantity > 0,
                StockQuantity = product.StockQuantity,
                Rating = (double)product.Rating,
                ReviewsCount = product.ReviewsCount,
                CategoryId = product.CategoryId,
                CategoryName = product.Category.Name,
                Seller = new ProductSellerSummaryDto
                {
                    Id = product.Seller.Id,
                    DisplayName = ServiceHelpers.ResolveSellerDisplayName(product.IsMarketplace, product.Seller.RoleId, product.Seller.CompanyName, product.Seller.FullName),
                    SellerType = ServiceHelpers.ResolveSellerType(product.IsMarketplace, product.Seller.RoleId, product.Seller.SellerType),
                    IsVerifiedSeller = product.IsMarketplace || product.Seller.RoleId == 1 || product.Seller.VerificationStatus == VerificationStatus.Approved,
                    Rating = (double)product.Seller.Rating,
                    ReviewsCount = sellerReviewsCount
                }
            }
        };
    }

    /// <summary>
    /// Removes a product from the authenticated buyer's wishlist.
    /// </summary>
    public async Task RemoveFromWishlistAsync(
        int productId,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();
        currentUser.EnsureOwner(userId);

        var wishlistItem = await db.Wishlists
            .FirstOrDefaultAsync(w => w.UserId == userId && w.ProductId == productId, cancellationToken)
            ?? throw new NotFoundException($"Product with ID {productId} was not found in your wishlist.");

        db.Wishlists.Remove(wishlistItem);
        await db.SaveChangesAsync(cancellationToken);
    }

    // ─────────────────────── IOrderService ───────────────────────

    /// <summary>
    /// Creates orders grouped by seller from the buyer's current shopping cart and decrements product stock.
    /// </summary>
    public async Task<CheckoutOrdersResponse> CreateOrdersFromCartAsync(
        CreateOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();
        currentUser.EnsureOwner(userId);

        var buyer = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new UnauthorizedException();

        ServiceHelpers.EnsureEmailConfirmed(buyer);

        // Only individual users and FOP accounts (RoleId 3) can act as buyers and place orders.
        if (buyer.RoleId != 3)
        {
            throw new ForbiddenException(
                "Only individual users and FOP accounts can place orders.",
                "BUYER_ROLE_REQUIRED");
        }

        var cartItems = await db.CartItems
            .Include(ci => ci.Product)
                .ThenInclude(p => p.Seller)
            .Include(ci => ci.Product)
                .ThenInclude(p => p.Images)
            .Where(ci => ci.Cart.UserId == userId && !ci.Product.IsDeleted)
            .ToListAsync(cancellationToken);

        if (request.SellerIds is { Count: > 0 })
        {
            var sellerFilter = request.SellerIds.ToHashSet();
            cartItems = cartItems.Where(ci => sellerFilter.Contains(ci.Product.SellerId)).ToList();
        }

        if (cartItems.Count == 0)
        {
            throw new BadRequestException("Your shopping cart is empty.", "CART_EMPTY");
        }

        foreach (var item in cartItems)
        {
            if (item.Product.StockQuantity < item.Quantity)
            {
                throw new BadRequestException(
                    $"Insufficient stock for product '{item.Product.Title}'.",
                    "INSUFFICIENT_STOCK");
            }
        }

        var shippingAddress = $"{request.Shipping.City}, {request.Shipping.AddressOrBranch} ({request.Shipping.RecipientFullName}, {request.Shipping.RecipientPhone})";
        var stagedOrders = new List<(Order Order, ApplicationUser Seller, List<CartItem> GroupItems, decimal GroupTotal)>();

        foreach (var sellerGroup in cartItems.GroupBy(ci => ci.Product.SellerId))
        {
            var groupItems = sellerGroup.ToList();
            var seller = groupItems[0].Product.Seller;
            var groupTotal = groupItems.Sum(ci => ci.Product.Price * ci.Quantity);

            var order = new Order
            {
                UserId = userId,
                TotalPrice = groupTotal,
                ShippingAddress = shippingAddress.Length > 500 ? shippingAddress[..500] : shippingAddress,
                PaymentMethod = request.PaymentMethod,
                PaymentStatus = PaymentStatus.Pending,
                OrderStatus = OrderStatus.Created,
                CreatedAt = DateTime.UtcNow
            };

            foreach (var ci in groupItems)
            {
                ci.Product.StockQuantity -= ci.Quantity;
                order.Items.Add(new OrderItem
                {
                    ProductId = ci.ProductId,
                    SellerId = ci.Product.SellerId,
                    Quantity = ci.Quantity,
                    PriceAtPurchase = ci.Product.Price,
                    OrderStatus = OrderStatus.Created
                });
            }

            db.Orders.Add(order);
            stagedOrders.Add((order, seller, groupItems, groupTotal));
        }

        // Persist all seller orders, stock decrements, and cart cleanup atomically in one SaveChanges call.
        db.CartItems.RemoveRange(cartItems);
        await db.SaveChangesAsync(cancellationToken);

        var createdOrders = stagedOrders.Select(entry => new OrderDetailsResponse
        {
            Id = entry.Order.Id,
            OrderNumber = $"ORD-{entry.Order.Id:D6}",
            BuyerId = userId,
            BuyerName = buyer.FullName,
            SellerId = entry.Seller.Id,
            SellerName = !string.IsNullOrWhiteSpace(entry.Seller.CompanyName) ? entry.Seller.CompanyName : entry.Seller.FullName,
            Status = entry.Order.OrderStatus,
            PaymentMethod = request.PaymentMethod,
            PaymentStatus = entry.Order.PaymentStatus,
            Shipping = request.Shipping,
            Items = entry.GroupItems.Select(ci => new OrderItemDto
            {
                ProductId = ci.ProductId,
                ProductTitle = ci.Product.Title,
                ProductImageUrl = ci.Product.Images.OrderBy(i => i.SortOrder).Select(i => i.FilePath).FirstOrDefault(),
                UnitPriceUah = ci.Product.Price,
                Quantity = ci.Quantity
            }).ToList(),
            TotalAmountUah = entry.GroupTotal,
            CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(entry.Order.CreatedAt, DateTimeKind.Utc)),
            UpdatedAt = new DateTimeOffset(DateTime.SpecifyKind(entry.Order.CreatedAt, DateTimeKind.Utc))
        }).ToList();

        return new CheckoutOrdersResponse
        {
            Orders = createdOrders,
            GrandTotalUah = createdOrders.Sum(o => o.TotalAmountUah)
        };
    }

    public async Task<PagedResponse<OrderSummaryDto>> GetMyBuyerOrdersAsync(
        OrderFilterQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();
        currentUser.EnsureOwner(userId);

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var ordersQuery = db.Orders
            .AsNoTracking()
            .Where(o => o.UserId == userId);

        if (query.Status.HasValue)
        {
            ordersQuery = ordersQuery.Where(o => o.OrderStatus == query.Status.Value);
        }

        var totalCount = await ordersQuery.CountAsync(cancellationToken);
        var items = await ordersQuery
            .OrderByDescending(o => o.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(o => new OrderSummaryDto
            {
                Id = o.Id,
                OrderNumber = $"ORD-{o.Id:D6}",
                BuyerId = o.UserId,
                BuyerName = o.User.FullName,
                SellerId = o.Items.Select(i => i.SellerId).FirstOrDefault(),
                SellerName = o.Items.Select(i => i.Seller.CompanyName ?? i.Seller.FullName).FirstOrDefault() ?? string.Empty,
                Status = o.OrderStatus,
                PaymentStatus = o.PaymentStatus,
                DeliveryMethod = DeliveryMethod.Courier,
                TotalItemsCount = o.Items.Sum(i => i.Quantity),
                TotalAmountUah = o.TotalPrice,
                CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(o.CreatedAt, DateTimeKind.Utc))
            })
            .ToListAsync(cancellationToken);

        return new PagedResponse<OrderSummaryDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<PagedResponse<OrderSummaryDto>> GetMySellerOrdersAsync(
        OrderFilterQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();
        currentUser.EnsureOwner(userId);

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var ordersQuery = db.Orders
            .AsNoTracking()
            .Where(o => o.Items.Any(i => i.SellerId == userId));

        if (query.Status.HasValue)
        {
            ordersQuery = ordersQuery.Where(o => o.OrderStatus == query.Status.Value);
        }

        var totalCount = await ordersQuery.CountAsync(cancellationToken);
        var items = await ordersQuery
            .OrderByDescending(o => o.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(o => new OrderSummaryDto
            {
                Id = o.Id,
                OrderNumber = $"ORD-{o.Id:D6}",
                BuyerId = o.UserId,
                BuyerName = o.User.FullName,
                SellerId = userId,
                SellerName = o.Items.Where(i => i.SellerId == userId).Select(i => i.Seller.CompanyName ?? i.Seller.FullName).FirstOrDefault() ?? string.Empty,
                Status = o.OrderStatus,
                PaymentStatus = o.PaymentStatus,
                DeliveryMethod = DeliveryMethod.Courier,
                TotalItemsCount = o.Items.Where(i => i.SellerId == userId).Sum(i => i.Quantity),
                TotalAmountUah = o.Items.Where(i => i.SellerId == userId).Sum(i => i.PriceAtPurchase * i.Quantity),
                CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(o.CreatedAt, DateTimeKind.Utc))
            })
            .ToListAsync(cancellationToken);

        return new PagedResponse<OrderSummaryDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<OrderDetailsResponse> GetOrderByIdAsync(
        int orderId,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();

        var order = await db.Orders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.Items)
                .ThenInclude(i => i.Product)
                    .ThenInclude(p => p.Images)
            .Include(o => o.Items)
                .ThenInclude(i => i.Seller)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken)
            ?? throw new NotFoundException($"Order with ID {orderId} was not found.");

        var isParticipant = order.UserId == userId || order.Items.Any(i => i.SellerId == userId) || currentUser.IsAdmin;
        if (!isParticipant)
        {
            throw new ForbiddenException("You do not have permission to view this order.");
        }

        var firstSeller = order.Items.FirstOrDefault()?.Seller;

        return new OrderDetailsResponse
        {
            Id = order.Id,
            OrderNumber = $"ORD-{order.Id:D6}",
            BuyerId = order.UserId,
            BuyerName = order.User.FullName,
            SellerId = firstSeller?.Id ?? 0,
            SellerName = firstSeller is not null ? (firstSeller.CompanyName ?? firstSeller.FullName) : string.Empty,
            Status = order.OrderStatus,
            PaymentMethod = order.PaymentMethod,
            PaymentStatus = order.PaymentStatus,
            Shipping = new ShippingDetailsDto
            {
                RecipientFullName = order.User.FullName,
                RecipientPhone = order.User.PhoneNumber ?? string.Empty,
                DeliveryMethod = DeliveryMethod.Courier,
                City = string.Empty,
                AddressOrBranch = order.ShippingAddress
            },
            TrackingNumber = order.Items.Select(i => i.TrackingNumber).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t)),
            Items = order.Items.Select(i => new OrderItemDto
            {
                ProductId = i.ProductId,
                ProductTitle = i.Product.Title,
                ProductImageUrl = i.Product.Images.OrderBy(img => img.SortOrder).Select(img => img.FilePath).FirstOrDefault(),
                UnitPriceUah = i.PriceAtPurchase,
                Quantity = i.Quantity
            }).ToList(),
            TotalAmountUah = order.TotalPrice,
            CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(order.CreatedAt, DateTimeKind.Utc)),
            UpdatedAt = new DateTimeOffset(DateTime.SpecifyKind(order.CreatedAt, DateTimeKind.Utc))
        };
    }

    public async Task<OrderDetailsResponse> UpdateOrderStatusAsync(
        int orderId,
        UpdateOrderStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();

        var order = await db.Orders
            .Include(o => o.Items)
                .ThenInclude(i => i.Product)
            .Include(o => o.PaymentTransactions)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken)
            ?? throw new NotFoundException($"Order with ID {orderId} was not found.");

        var isBuyer = order.UserId == userId;
        var isSeller = order.Items.Any(i => i.SellerId == userId);
        var isAdmin = currentUser.IsAdmin;

        if (!isBuyer && !isSeller && !isAdmin)
        {
            throw new ForbiddenException("You do not have permission to update this order.");
        }

        var previousStatus = order.OrderStatus;
        var targetStatus = request.Status;

        if (previousStatus != targetStatus)
        {
            ValidateOrderStatusTransition(previousStatus, targetStatus, isBuyer, isSeller, isAdmin);

            var wasActive = previousStatus is not (OrderStatus.Cancelled or OrderStatus.Returned);
            var isNowReversed = targetStatus is OrderStatus.Cancelled or OrderStatus.Returned;

            // Restore reserved inventory when an active order is cancelled or returned.
            if (wasActive && isNowReversed)
            {
                foreach (var item in order.Items)
                {
                    item.Product.StockQuantity += item.Quantity;
                }
            }

            if (targetStatus == OrderStatus.Paid)
            {
                order.PaymentStatus = PaymentStatus.Succeeded;
            }
            else if (targetStatus == OrderStatus.Returned && order.PaymentStatus == PaymentStatus.Succeeded)
            {
                order.PaymentStatus = PaymentStatus.Refunded;
                var succeededTx = order.PaymentTransactions
                    .OrderByDescending(p => p.CreatedAt)
                    .ThenByDescending(p => p.Id)
                    .FirstOrDefault(p => p.Status == PaymentStatus.Succeeded);
                if (succeededTx is not null)
                {
                    succeededTx.Status = PaymentStatus.Refunded;
                    succeededTx.ProcessedAt = DateTime.UtcNow;
                }
            }
        }

        order.OrderStatus = targetStatus;
        foreach (var item in order.Items)
        {
            item.OrderStatus = targetStatus;
            if (!string.IsNullOrWhiteSpace(request.TrackingNumber))
            {
                item.TrackingNumber = request.TrackingNumber.Trim();
            }
        }

        if (isAdmin)
        {
            await ServiceHelpers.WriteAuditLogAsync(
                db,
                currentUser,
                action: "UpdateOrderStatus",
                targetEntityType: nameof(Order),
                targetEntityId: order.Id.ToString(),
                details: $"Changed order #{order.Id} status from {previousStatus} to {targetStatus}.",
                cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        return await GetOrderByIdAsync(orderId, cancellationToken);
    }

    // ─────────────────────── Helpers ───────────────────────

    private static void ValidateOrderStatusTransition(
        OrderStatus current,
        OrderStatus target,
        bool isBuyer,
        bool isSeller,
        bool isAdmin)
    {
        if (isAdmin)
        {
            return;
        }

        if (current is OrderStatus.Cancelled or OrderStatus.Returned or OrderStatus.Completed)
        {
            throw new BadRequestException(
                $"Cannot transition order from terminal status '{current}' to '{target}'.",
                "INVALID_ORDER_STATUS_TRANSITION");
        }

        switch (target)
        {
            case OrderStatus.Paid:
                throw new ForbiddenException(
                    "Only payment confirmation or an administrator can mark an order as Paid.",
                    "ORDER_STATUS_FORBIDDEN");

            case OrderStatus.ConfirmedBySeller:
                if (!isSeller)
                    throw new ForbiddenException("Only the seller can confirm an order.", "ORDER_STATUS_FORBIDDEN");
                if (current is not (OrderStatus.Created or OrderStatus.Paid))
                    throw new BadRequestException($"Cannot confirm order in status '{current}'.", "INVALID_ORDER_STATUS_TRANSITION");
                break;

            case OrderStatus.Shipped:
                if (!isSeller)
                    throw new ForbiddenException("Only the seller can mark an order as Shipped.", "ORDER_STATUS_FORBIDDEN");
                if (current is not (OrderStatus.Paid or OrderStatus.ConfirmedBySeller))
                    throw new BadRequestException($"Cannot ship order in status '{current}'.", "INVALID_ORDER_STATUS_TRANSITION");
                break;

            case OrderStatus.Delivered:
                if (!isSeller)
                    throw new ForbiddenException("Only the seller can mark an order as Delivered.", "ORDER_STATUS_FORBIDDEN");
                if (current != OrderStatus.Shipped)
                    throw new BadRequestException($"Cannot mark order in status '{current}' as Delivered.", "INVALID_ORDER_STATUS_TRANSITION");
                break;

            case OrderStatus.Completed:
                if (!isBuyer)
                    throw new ForbiddenException("Only the buyer can mark a delivered order as Completed.", "ORDER_STATUS_FORBIDDEN");
                if (current != OrderStatus.Delivered)
                    throw new BadRequestException($"Only a Delivered order can be marked Completed (current: '{current}').", "INVALID_ORDER_STATUS_TRANSITION");
                break;

            case OrderStatus.Cancelled:
                if (isBuyer && current is not (OrderStatus.Created or OrderStatus.Paid))
                    throw new BadRequestException($"Buyers can only cancel orders before shipment (current: '{current}').", "INVALID_ORDER_STATUS_TRANSITION");
                if (isSeller && !isBuyer && current is not (OrderStatus.Created or OrderStatus.Paid or OrderStatus.ConfirmedBySeller))
                    throw new BadRequestException($"Sellers can only cancel orders before shipment (current: '{current}').", "INVALID_ORDER_STATUS_TRANSITION");
                break;

            case OrderStatus.Returned:
                if (!isBuyer)
                    throw new ForbiddenException("Only the buyer or an administrator can initiate a return.", "ORDER_STATUS_FORBIDDEN");
                if (current != OrderStatus.Delivered)
                    throw new BadRequestException($"Only a Delivered order can be returned (current: '{current}').", "INVALID_ORDER_STATUS_TRANSITION");
                break;

            default:
                throw new BadRequestException($"Unsupported order status transition to '{target}'.", "INVALID_ORDER_STATUS_TRANSITION");
        }
    }

    private int RequireAuthenticatedUserId() => ServiceHelpers.RequireAuthenticatedUserId(currentUser);

    private static string ResolveSellerDisplayName(
        bool isMarketplace,
        int sellerRoleId,
        string? companyName,
        string fullName) =>
        ServiceHelpers.ResolveSellerDisplayName(isMarketplace, sellerRoleId, companyName, fullName);

    private static SellerType ResolveSellerType(bool isMarketplace, int sellerRoleId, SellerType? sellerType) =>
        ServiceHelpers.ResolveSellerType(isMarketplace, sellerRoleId, sellerType);

    private static string GenerateSlug(string title, int id) =>
        ServiceHelpers.GenerateSlug(title, id);
}
