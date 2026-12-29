namespace FutureShopBackend.Domain.Enums;

/// <summary>
/// Supported behavioral signal types collected for personalized recommendations.
/// </summary>
public enum BehaviorEventType
{
    ProductView,
    QuickView,
    AddToCompare,
    AddToWishlist,
    AddToCart,
    Search,
    Filter
}
