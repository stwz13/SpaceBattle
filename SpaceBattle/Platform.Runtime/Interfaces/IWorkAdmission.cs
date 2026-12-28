namespace Platform.Runtime;

internal interface IWorkAdmission
{
    bool Accepting { get; }
    bool Canceled { get; }
    bool Enter(bool continuation);
    void Leave();
    void Fail(Exception error);
}
