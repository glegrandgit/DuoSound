using DuoSound.Core;
using Xunit;
namespace DuoSound.Tests;
public sealed class TwoHeadphoneRulesTests
{
    [Fact] public void DirectRouteRequiresExactlyOneSelectedDefaultOutput()
    {
        (string,bool)[] outputs={("a",true),("b",true)};
        Assert.True(TwoHeadphoneRules.CanStartDirect(outputs,"a"));
        Assert.True(TwoHeadphoneRules.CanStartDirect(outputs,"b"));
        Assert.False(TwoHeadphoneRules.CanStartDirect(outputs,"speaker"));
        Assert.False(TwoHeadphoneRules.CanStartDirect(new[]{("a",true),("a",true)},"a"));
        Assert.False(TwoHeadphoneRules.CanStartDirect(new[]{("a",true),("b",false)},"a"));
    }
    [Fact] public void TwoDistinctAvailableOutputsAndSeparateConfirmedSourceAreRequired()
    {
        (string,bool)[] good={("a",true),("b",true)};
        Assert.True(TwoHeadphoneRules.CanStart(good,"source",true));
        Assert.False(TwoHeadphoneRules.CanStart(good,"source",false));
        Assert.False(TwoHeadphoneRules.CanStart(good,"a",true));
        Assert.False(TwoHeadphoneRules.CanStart(new[]{("a",true)},"source",true));
        Assert.False(TwoHeadphoneRules.CanStart(new[]{("a",true),("b",true),("c",true)},"source",true));
        Assert.False(TwoHeadphoneRules.CanStart(new[]{("a",true),("a",true)},"source",true));
        Assert.False(TwoHeadphoneRules.CanStart(new[]{("a",true),("b",false)},"source",true));
    }
}
