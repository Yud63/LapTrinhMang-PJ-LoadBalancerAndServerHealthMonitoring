
using LoadBalancer.Core;
using BackendNode = LoadBalancer.Core.Backend;

namespace Tests;

public class AlgorithmTests
{
    private static BackendPool CreatePool(int count)
    {
        var pool = new BackendPool();

        for (int i = 1; i <= count; i++)
        {
            pool.Add(new BackendNode($"b{i}", "127.0.0.1", 9000 + i));
        }

        return pool;
    }

    private static void SetState(BackendNode backend, BackendState state)
    {
        if (state == BackendState.Down)
        {
            backend.ReportFailure(1);
        }
        else if (state == BackendState.Disabled)
        {
            backend.Disable();
        }
    }

    private static void SetActive(BackendNode backend, int count)
    {
        for (int i = 0; i < count; i++)
        {
            backend.ConnectionOpened();
        }
    }

    // ----------Thuật toán chia vòng Round Robin ----------

    [Fact]
    public void RoundRobin_ChiaLanLuot()
    {
        var pool = CreatePool(3);
        var algo = new RoundRobinAlgorithm();

        string[] expected = { "b1", "b2", "b3", "b1", "b2", "b3" };

        foreach (var name in expected)
        {
            var chosen = algo.Select(pool);
            Assert.NotNull(chosen);
            Assert.Equal(name, chosen.Name);
        }
    }

    [Theory]
    [InlineData(BackendState.Down)]
    [InlineData(BackendState.Disabled)]
    public void RoundRobin_BoQuaServerKhongUp(BackendState state)
    {
        var pool = CreatePool(3);
        SetState(pool.GetAll()[1], state);

        var algo = new RoundRobinAlgorithm();

        string[] expected = { "b1", "b3", "b1", "b3" };

        foreach (var name in expected)
        {
            var chosen = algo.Select(pool);
            Assert.NotNull(chosen);
            Assert.Equal(name, chosen.Name);
        }
    }

    [Fact]
    public void RoundRobin_KhongConServerUp_TraVeNull()
    {
        var pool = CreatePool(2);

        foreach (var backend in pool.GetAll())
        {
            SetState(backend, BackendState.Down);
        }

        Assert.Null(new RoundRobinAlgorithm().Select(pool));
    }

    [Fact]
    public void RoundRobin_KhongChonLaiServerBiLoaiRa()
    {
        var pool = CreatePool(3);
        var failed = pool.GetAll()[0];
        var algo = new RoundRobinAlgorithm();

        for (int i = 0; i < 4; i++)
        {
            var chosen = algo.Select(pool, failed);

            Assert.NotNull(chosen);
            Assert.NotEqual("b1", chosen.Name);
        }
    }

    [Fact]
    public void RoundRobin_ChiConMotServerVaBiLoaiRa_TraVeNull()
    {
        var pool = CreatePool(1);

        Assert.Null(
            new RoundRobinAlgorithm().Select(pool, pool.GetAll()[0])
        );
    }

    // ----------Thuật toán kết nối ít nhất Least Connections  ----------

    [Fact]
    public void LeastConnections_ChonServerItKetNoiNhat()
    {
        var pool = CreatePool(3);
        var all = pool.GetAll();

        SetActive(all[0], 5);
        SetActive(all[1], 2);
        SetActive(all[2], 8);

        var chosen = new LeastConnectionsAlgorithm().Select(pool);

        Assert.NotNull(chosen);
        Assert.Equal("b2", chosen.Name);
    }

    [Fact]
    public void LeastConnections_BoQuaServerKhongUp()
    {
        var pool = CreatePool(3);
        var all = pool.GetAll();

        SetActive(all[0], 5);
        SetActive(all[1], 2);
        SetActive(all[2], 8);

        SetState(all[1], BackendState.Down);

        var chosen = new LeastConnectionsAlgorithm().Select(pool);

        Assert.NotNull(chosen);
        Assert.Equal("b1", chosen.Name);
    }

    [Fact]
    public void LeastConnections_HoaThiChonTheoThuTu()
    {
        var pool = CreatePool(3);

        foreach (var backend in pool.GetAll())
        {
            SetActive(backend, 1);
        }

        var chosen = new LeastConnectionsAlgorithm().Select(pool);

        Assert.NotNull(chosen);
        Assert.Equal("b1", chosen.Name);
    }

    [Fact]
    public void LeastConnections_KhongChonLaiServerBiLoaiRa()
    {
        var pool = CreatePool(3);
        var all = pool.GetAll();

        SetActive(all[0], 5);
        SetActive(all[1], 1);
        SetActive(all[2], 8);

        var chosen = new LeastConnectionsAlgorithm().Select(pool, all[1]);

        Assert.NotNull(chosen);
        Assert.Equal("b1", chosen.Name);
    }

    [Fact]
    public void LeastConnections_PoolRong_TraVeNull()
    {
        Assert.Null(
            new LeastConnectionsAlgorithm().Select(new BackendPool())
        );
    }

    // ----------Kiểm tra số lượng kết nối ----------

    [Fact]
    public void ActiveConnections_TangGiamDung()
    {
        var backend = new BackendNode("b1", "127.0.0.1", 9001);

        SetActive(backend, 3);

        backend.ConnectionClosed();
        backend.ConnectionClosed();

        Assert.Equal(1, backend.ActiveConnections);
    }

    // ----------  Kiểm tra trạng thái UP / DOWN / DISABLED  ----------

    [Fact]
    public void State_UpThanhDown_SauBaLanLoiLienTiep()
    {
        var backend = new BackendNode("b1", "127.0.0.1", 9001);

        Assert.False(backend.ReportFailure(3));
        Assert.False(backend.ReportFailure(3));
        Assert.Equal(BackendState.Up, backend.State);

        Assert.True(backend.ReportFailure(3));
        Assert.Equal(BackendState.Down, backend.State);
    }

    [Fact]
    public void State_LoiKhongLienTiep_VanUp()
    {
        var backend = new BackendNode("b1", "127.0.0.1", 9001);

        backend.ReportFailure(3);
        backend.ReportFailure(3);
        backend.ReportSuccess(2);
        backend.ReportFailure(3);
        backend.ReportFailure(3);

        Assert.Equal(BackendState.Up, backend.State);
    }

    [Fact]
    public void State_DownThanhUp_SauHaiPongLienTiep()
    {
        var backend = new BackendNode("b1", "127.0.0.1", 9001);

        SetState(backend, BackendState.Down);

        Assert.False(backend.ReportSuccess(2));
        Assert.Equal(BackendState.Down, backend.State);

        Assert.True(backend.ReportSuccess(2));
        Assert.Equal(BackendState.Up, backend.State);
    }

    [Fact]
    public void State_PongBiNgatQuang_VanDown()
    {
        var backend = new BackendNode("b1", "127.0.0.1", 9001);

        SetState(backend, BackendState.Down);

        backend.ReportSuccess(2);
        backend.ReportFailure(3);
        backend.ReportSuccess(2);

        Assert.Equal(BackendState.Down, backend.State);
    }

    [Fact]
    public void State_Disabled_BoQuaHealthCheck()
    {
        var backend = new BackendNode("b1", "127.0.0.1", 9001);

        backend.Disable();

        Assert.False(backend.ReportFailure(1));
        Assert.False(backend.ReportSuccess(1));

        Assert.Equal(BackendState.Disabled, backend.State);
    }

    [Fact]
    public void State_BatLaiTuDisabled_ThanhUp()
    {
        var backend = new BackendNode("b1", "127.0.0.1", 9001);

        backend.Disable();
        backend.Enable();

        Assert.Equal(BackendState.Up, backend.State);
    }
}
