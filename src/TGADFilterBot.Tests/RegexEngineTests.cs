using TGADFilterBot.Core.Application.Services;

namespace TGADFilterBot.Tests;

/// <summary>RegexEngine 的冒烟测试。</summary>
public class RegexEngineTests
{
    [Theory]
    [InlineData("(免费|优惠|折扣)", true)]      // 合法正则
    [InlineData("下单.*链接", true)]             // 合法正则
    [InlineData("(", false)]                     // 未闭合分组
    [InlineData("*abc", false)]                  // 重复符无前置
    [InlineData("", true)]                       // 空串为合法正则
    [InlineData("^[A-Z]{3,5}$", true)]           // 带锚点的合法正则
    public void IsValidPattern_应正确判断正则合法性(string pattern, bool expected)
    {
        Assert.Equal(expected, RegexEngine.IsValidPattern(pattern));
    }
}
