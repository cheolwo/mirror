namespace Hongdal.Branch.Domain;

// 지금 화면을 쓰는 사람. 권한은 늘 서버에서 이 값으로 가른다.
public sealed record Actor(int UserId, Role Role, int? BranchId, int? RiderId, string DisplayName)
{
    public bool IsOwner => Role == Role.Owner;

    public bool CanManageBranch(int branchId) => Role == Role.Owner || (Role == Role.Manager && BranchId == branchId);

    public void EnsureCanManageBranch(int branchId)
    {
        if (!CanManageBranch(branchId)) throw new ScopeViolationException($"지사 {branchId}에 대한 권한이 없습니다.");
    }
}

public sealed class ScopeViolationException(string message) : Exception(message);
