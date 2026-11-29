using HabitFlow.BLL;
using HabitFlow.Domain;

namespace HabitFlow.IntegrationTests;

/// <summary>Bọc Unit of Work thật; IOccurrenceRepository.AddRange ghi được vài dòng rồi ném lỗi giữa giao dịch.</summary>
public sealed class FaultyUnitOfWorkFactory(IUnitOfWorkFactory inner, int failAfter) : IUnitOfWorkFactory
{
    public IUnitOfWork Begin() => new FaultyUnitOfWork(inner.Begin(), failAfter);

    private sealed class FaultyUnitOfWork(IUnitOfWork inner, int failAfter) : IUnitOfWork
    {
        public IUserRepository Users => inner.Users;
        public ICategoryRepository Categories => inner.Categories;
        public IHabitRepository Habits => inner.Habits;
        public IPlanRepository Plans => inner.Plans;
        public IOccurrenceRepository Occurrences { get; } = new FaultyOccurrences(inner.Occurrences, failAfter);
        public IJournalRepository Journals => inner.Journals;
        public void Commit() => inner.Commit();
        public void Dispose() => inner.Dispose();
    }

    private sealed class FaultyOccurrences(IOccurrenceRepository inner, int failAfter) : IOccurrenceRepository
    {
        public void AddRange(IEnumerable<HabitOccurrence> occurrences)
        {
            inner.AddRange(occurrences.Take(failAfter));
            throw new InvalidOperationException("Lỗi giả lập giữa giao dịch (mất điện, đầy đĩa...).");
        }

        public IReadOnlyList<OccurrenceRecord> Search(int userId, OccurrenceFilter filter) => inner.Search(userId, filter);
        public IReadOnlyList<OccurrenceRecord> FindByIds(int userId, IReadOnlyCollection<int> ids) => inner.FindByIds(userId, ids);
        public void Update(HabitOccurrence occurrence) => inner.Update(occurrence);
        public int DeleteUnrecorded(int planId, DateTime notBefore) => inner.DeleteUnrecorded(planId, notBefore);
        public int CountRecorded(int planHabitId) => inner.CountRecorded(planHabitId);
    }
}
