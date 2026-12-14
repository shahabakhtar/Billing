using Billing.Core.Domain.Entities;

namespace Billing.UnitTests.Billing;

public class FeatureParentTests
{
    [Fact]
    public void AParent_IsATopLevelFeatureOfTheSameApplication()
    {
        var features = ApplicationFeatures.FeatureSet().ToDictionary(feature => feature.Id);

        foreach (var child in features.Values.Where(feature => feature.ParentFeatureId != null))
        {
            var parent = features[child.ParentFeatureId!.Value];
            Assert.Equal(child.ApplicationId, parent.ApplicationId);
            Assert.Null(parent.ParentFeatureId);
            // A feature every plan must have can't depend on one a plan may leave out.
            Assert.True(!child.IsMandatory || parent.IsMandatory);
        }
    }

    [Fact]
    public void BoardsAndClientManagement_BelongToProjects()
    {
        var features = ApplicationFeatures.FeatureSet().ToDictionary(feature => feature.Id);

        Assert.Equal(ApplicationFeatures.SuitesProjectsId, features[ApplicationFeatures.SuitesBoardsId].ParentFeatureId);
        Assert.Equal(ApplicationFeatures.SuitesProjectsId, features[ApplicationFeatures.SuitesClientManagementId].ParentFeatureId);
    }
}
