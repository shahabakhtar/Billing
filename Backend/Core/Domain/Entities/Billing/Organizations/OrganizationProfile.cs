namespace Billing.Core.Domain.Entities.Billing;

public enum CompanySize
{
    From1To10 = 0,
    From11To50 = 1,
    From51To200 = 2,
    From201To500 = 3,
    From501To1000 = 4,
    Over1000 = 5
}

public enum Industry
{
    SoftwareAndIt = 0,
    MarketingAndAdvertising = 1,
    EcommerceAndRetail = 2,
    FinanceAndInsurance = 3,
    Healthcare = 4,
    Education = 5,
    ConsultingAndServices = 6,
    MediaAndEntertainment = 7,
    NonProfit = 8,
    Other = 9
}

public enum ReferralSource
{
    GoogleSearch = 0,
    SocialMedia = 1,
    LinkedIn = 2,
    YouTube = 3,
    FriendOrColleague = 4,
    BlogOrArticle = 5,
    Event = 6,
    Other = 7
}
