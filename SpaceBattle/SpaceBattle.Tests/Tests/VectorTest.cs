using SpaceBattle.Lib;


public class VectorTest
{
    [Fact]
    public void Addition_Does_Not_Change_Either_Operand()
    {
        var left = new Vector(12, 5);
        var right = new Vector(-7, 3);

        var result = left + right;

        Assert.Equal(new Vector(5, 8), result);
        Assert.Equal(new Vector(12, 5), left);
        Assert.Equal(new Vector(-7, 3), right);
        Assert.NotSame(left, result);
        Assert.NotSame(right, result);
    }

    [Fact]
    public void Changing_The_Input_Array_Does_Not_Change_The_Vector()
    {
        int[] coordinates = [1, 2];
        var vector = new Vector(coordinates);
        var hash = vector.GetHashCode();
        coordinates[0] = 99;
        Assert.Equal(new Vector([1, 2]), vector);
        Assert.Equal(hash, vector.GetHashCode());
    }

    [Fact]
    public void Changing_The_Read_Coordinates_Leaves_The_Saved_Position_Intact()
    {
        var position = new Vector(1, 2);
        var item = new GameItem(new Dictionary<string, object> { ["Position"] = position });
        var hash = position.GetHashCode();

        var coordinates = ((Vector)item.GetProperty("Position")).Coordinates;
        coordinates[0] = 99;

        Assert.Equal(new[] { 1, 2 }, ((Vector)item.GetProperty("Position")).Coordinates);
        Assert.Equal(hash, position.GetHashCode());
    }

    [Fact]
    public void TestCreateVector_Positive()
    {
        var coords = new int[] { 1, 2, 3 };

        var vec = new Vector(coords);

        Assert.NotNull(vec);
        Assert.Equal(3, vec.Dim);
    }

    [Fact]
    public void TestAdditionCorrectCoordinatesReternsSum()
    {
        var vec1 = new Vector(new int[] { 1, -1, 2 });
        var vec2 = new Vector(new int[] { -1, 1, -2 });
        var expected = new Vector(new int[] { 0, 0, 0 });

        var sumVec = vec1 + vec2;

        Assert.Equal(expected, sumVec);
    }

    [Fact]
    public void TestAdditionalVectorsFromDiffrentDimensionsThrowsArgumentException()
    {
        var vec1 = new Vector(new int[] { 1, 2, 3 });
        var vec2 = new Vector(new int[] { 1, 2 });

        Assert.Throws<ArgumentException>(() => vec1 + vec2);
        Assert.Throws<ArgumentException>(() => vec2 + vec1);
    }

    [Fact]
    public void TestVectorsWithSameCoordinatesReturnsTrueWithEqualMethod()
    {
        var vec1 = new Vector(new int[] { 1, 2, 3 });
        var vec2 = new Vector(new int[] { 1, 2, 3 });

        Assert.True(vec1.Equals(vec2));
        Assert.True(vec2.Equals(vec1));
    }

    [Fact]
    public void TestVectorsWithSameCoordinatesReturnsTrueWithEqualOperator()
    {
        var vec1 = new Vector(new int[] { 1, 2, 3 });
        var vec2 = new Vector(new int[] { 1, 2, 3 });

        Assert.True(vec1 == vec2);

    }

    [Fact]
    public void TestVectorsWithDiffrenteCoordinatesReturnsFalseWithEqualMethod()
    {
        var vec1 = new Vector(new int[] { 1, 2, 3 });
        var vec2 = new Vector(new int[] { 4, 2, 3 });

        Assert.False(vec1.Equals(vec2));
        Assert.False(vec2.Equals(vec1));

    }

    [Fact]
    public void TestVectorAndArrayAreNotEqual()
    {
        var vec1 = new Vector(new int[] { 1, 2, 3 });
        var vec2 = new int[] { 1, 2, 3 };

        Assert.False(vec1.Equals(vec2));
    }

    [Fact]
    public void TestVectorsWithDiffrenteCoordinatesReturnsTrueWithNotEqualOperator()
    {
        var vec1 = new Vector(new int[] { 1, 2, 3 });
        var vec2 = new Vector(new int[] { 4, 2, 3 });

        Assert.True(vec1 != vec2);

    }

    [Fact]
    public void TestSameVectorsHaveSameHashCode()
    {
        var vec = new Vector(new int[] { 1, 2, 3 });

        var duplicateVec = new Vector(new int[] { 1, 2, 3 });

        Assert.Equal(vec.GetHashCode(), duplicateVec.GetHashCode());
    }

    [Fact]
    public void TestDiffrentVectorsHaveDiffrentHash()
    {
        var vec1 = new Vector(new int[] { 3, 4, 5 });

        var vec2 = new Vector(new int[] { 10, 11, 12 });

        Assert.NotEqual(vec1.GetHashCode(), vec2.GetHashCode());
    }

}
