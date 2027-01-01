namespace ApexPost.Courier.Services
{
    /// <summary>Shows a short native message. Implemented in each platform project.</summary>
    public interface IToastService
    {
        void Show(string message);
    }
}
