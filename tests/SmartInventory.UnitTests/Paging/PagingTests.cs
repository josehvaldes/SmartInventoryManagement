using FluentAssertions;
using SmartInventory.Application.Common.Paging;
using Xunit;

namespace SmartInventory.UnitTests.Paging
{
    public class PagingTests
    {
        [Theory]
        [InlineData(1, 2, new[] { 1, 2 })]
        [InlineData(2, 2, new[] { 3, 4 })]
        [InlineData(3, 2, new[] { 5 })]
        [InlineData(4, 2, new int[0])]
        [InlineData(int.MaxValue, 100, new int[0])] // (page - 1) * size does not fit in an int
        public void Should_TakeThatPage_When_SourceIsOrdered(int pageNumber, int pageSize, int[] expected)
        {
            var source = new[] { 3, 1, 5, 2, 4 }.AsQueryable().OrderBy(value => value);

            source.TakePage(pageNumber, pageSize).Should().Equal(expected);
        }
    }
}
