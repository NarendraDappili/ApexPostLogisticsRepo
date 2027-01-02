namespace ApexPost.Courier.Services;

/// <summary>Shows a short message. Implemented for each platform.</summary>
public interface IToastService
{
    void Show(string message);
}
