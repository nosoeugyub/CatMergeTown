using System;

[AttributeUsage(AttributeTargets.Class)]
public class RegisterServiceAttribute : Attribute
{
    public int Priority { get; }
    public Type RegisterAs { get; }

    // Priority: 숫자가 낮을수록 먼저 생성됨
    // registerAs: 특정 인터페이스로 등록하고 싶을 때 사용
    public RegisterServiceAttribute(int priority = 0, Type registerAs = null)
    {
        Priority = priority;
        RegisterAs = registerAs;
    }
}