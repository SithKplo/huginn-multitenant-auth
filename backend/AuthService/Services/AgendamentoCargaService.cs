using System.Data;
using System.Data.Common;
using System.Globalization;
using AuthService.Models;
using Dapper;

namespace AuthService.Services;

public sealed record AgendamentoCargaResult(
    bool Ok,
    int StatusCode,
    AgendamentoCargaResponse? Data,
    string? Error
);

/// <summary>
/// Serviço responsável pela gestão e persistência dos agendamentos de carga em tb_agendamentos_carga.
/// </summary>
public sealed class AgendamentoCargaService
{
    private static readonly HashSet<string> TiposRecorrenciaValidos =
    [
        "nao_repete",
        "por_hora",
        "semanal",
        "mensal",
        "anual",
        "manual",
        "diario",
        "cron"
    ];

    private sealed class AgendamentoCargaRow
    {
        public Guid IdAgendamentoCarga { get; init; }
        public Guid IdEmpresa { get; init; }
        public Guid IdConfiguracaoRepositorio { get; init; }
        public string? NmRepositorio { get; init; }
        public string NmAgendamento { get; init; } = string.Empty;
        public string DsTipoRecorrencia { get; init; } = string.Empty;
        public string? DsExpressaoCron { get; init; }
        public int NrIntervalo { get; init; }
        public short? NrMinutoHora { get; init; }
        public short? NrDiaSemana { get; init; }
        public short? NrDiaMes { get; init; }
        public short? NrMesAno { get; init; }
        public string? DsModoRecorrenciaMensal { get; init; }
        public DateTimeOffset? DtInicioExecucao { get; init; }
        public TimeSpan? TmHorarioExecucao { get; init; }
        public string DsTimezone { get; init; } = "America/Sao_Paulo";
        public string DsModoCarga { get; init; } = "incremental";
        public string? DsStatusUltimaExecucao { get; init; }
        public DateTimeOffset? DtUltimaExecucao { get; init; }
        public DateTimeOffset? DtProximaExecucao { get; init; }
        public string? DsUltimoErro { get; init; }
        public int NrTentativasFalha { get; init; }
        public bool IsAtivo { get; init; }
        public DateTimeOffset DtCriacao { get; init; }
        public DateTimeOffset DtAtualizacao { get; init; }
    }

    public async Task<IReadOnlyList<AgendamentoCargaResponse>> ListAsync(
        DbConnection conn,
        Guid idEmpresa,
        CancellationToken ct = default)
    {
        if (conn.State != ConnectionState.Open)
            await conn.OpenAsync(ct);

        const string sql = """
            SELECT
                a.id_agendamento_carga          AS IdAgendamentoCarga,
                a.id_empresa                    AS IdEmpresa,
                a.id_configuracao_repositorio   AS IdConfiguracaoRepositorio,
                r.nm_repositorio                AS NmRepositorio,
                a.nm_agendamento                AS NmAgendamento,
                a.ds_tipo_recorrencia           AS DsTipoRecorrencia,
                a.ds_expressao_cron             AS DsExpressaoCron,
                a.nr_intervalo                  AS NrIntervalo,
                a.nr_minuto_hora                AS NrMinutoHora,
                a.nr_dia_semana                 AS NrDiaSemana,
                a.nr_dia_mes                    AS NrDiaMes,
                a.nr_mes_ano                    AS NrMesAno,
                a.ds_modo_recorrencia_mensal    AS DsModoRecorrenciaMensal,
                a.dt_inicio_execucao            AS DtInicioExecucao,
                a.tm_horario_execucao           AS TmHorarioExecucao,
                a.ds_timezone                   AS DsTimezone,
                a.ds_modo_carga                 AS DsModoCarga,
                a.ds_status_ultima_execucao     AS DsStatusUltimaExecucao,
                a.dt_ultima_execucao            AS DtUltimaExecucao,
                a.dt_proxima_execucao           AS DtProximaExecucao,
                a.ds_ultimo_erro                AS DsUltimoErro,
                a.nr_tentativas_falha           AS NrTentativasFalha,
                a.is_ativo                      AS IsAtivo,
                a.dt_criacao                    AS DtCriacao,
                a.dt_atualizacao                AS DtAtualizacao
            FROM public.tb_agendamentos_carga a
            INNER JOIN public.tb_configuracoes_repositorio r
                ON r.id_configuracao_repositorio = a.id_configuracao_repositorio
            WHERE a.id_empresa = @IdEmpresa
            ORDER BY a.nm_agendamento ASC, a.dt_criacao DESC;
            """;

        var rows = await conn.QueryAsync<AgendamentoCargaRow>(
            new CommandDefinition(sql, new { IdEmpresa = idEmpresa }, cancellationToken: ct));

        return rows.Select(MapResponse).ToList();
    }

    public async Task<AgendamentoCargaResult> CreateAsync(
        DbConnection conn,
        Guid idEmpresa,
        AgendamentoCargaUpsertRequest req,
        CancellationToken ct = default)
    {
        var validation = ValidateAndNormalize(
            req, out var tipo, out var modo, out var tz, out var inicio, out var horario, out var modoMensal, out var cron);
        if (validation is not null)
            return new AgendamentoCargaResult(false, StatusCodes.Status400BadRequest, null, validation);

        if (conn.State != ConnectionState.Open)
            await conn.OpenAsync(ct);

        if (!await RepoBelongsToTenantAsync(conn, req.IdConfiguracaoRepositorio, idEmpresa, ct))
            return new AgendamentoCargaResult(false, StatusCodes.Status400BadRequest, null, "Repositório inválido para a empresa ativa.");

        var proximaExecucao = CalcularProximaExecucao(
            tipo, req.NrIntervalo, req.NrDiaSemana, req.NrDiaMes, req.NrMesAno, modoMensal, inicio, horario, tz, req.IsAtivo);

        const string sql = """
            INSERT INTO public.tb_agendamentos_carga (
                id_empresa,
                id_configuracao_repositorio,
                nm_agendamento,
                ds_tipo_recorrencia,
                ds_expressao_cron,
                nr_intervalo,
                nr_minuto_hora,
                nr_dia_semana,
                nr_dia_mes,
                nr_mes_ano,
                ds_modo_recorrencia_mensal,
                dt_inicio_execucao,
                tm_horario_execucao,
                ds_timezone,
                ds_modo_carga,
                ds_status_ultima_execucao,
                dt_proxima_execucao,
                is_ativo
            )
            SELECT
                @IdEmpresa,
                @IdRepo,
                @NmAgendamento,
                @DsTipoRecorrencia,
                @DsExpressaoCron,
                @NrIntervalo,
                @NrMinutoHora,
                @NrDiaSemana,
                @NrDiaMes,
                @NrMesAno,
                @DsModoRecorrenciaMensal,
                @DtInicioExecucao,
                @TmHorarioExecucao,
                @DsTimezone,
                @DsModoCarga,
                'pendente',
                @DtProximaExecucao,
                @IsAtivo
            RETURNING
                id_agendamento_carga          AS IdAgendamentoCarga,
                id_empresa                    AS IdEmpresa,
                id_configuracao_repositorio   AS IdConfiguracaoRepositorio,
                (SELECT nm_repositorio FROM public.tb_configuracoes_repositorio WHERE id_configuracao_repositorio = @IdRepo) AS NmRepositorio,
                nm_agendamento                AS NmAgendamento,
                ds_tipo_recorrencia           AS DsTipoRecorrencia,
                ds_expressao_cron             AS DsExpressaoCron,
                nr_intervalo                  AS NrIntervalo,
                nr_minuto_hora                AS NrMinutoHora,
                nr_dia_semana                 AS NrDiaSemana,
                nr_dia_mes                    AS NrDiaMes,
                nr_mes_ano                    AS NrMesAno,
                ds_modo_recorrencia_mensal    AS DsModoRecorrenciaMensal,
                dt_inicio_execucao            AS DtInicioExecucao,
                tm_horario_execucao           AS TmHorarioExecucao,
                ds_timezone                   AS DsTimezone,
                ds_modo_carga                 AS DsModoCarga,
                ds_status_ultima_execucao     AS DsStatusUltimaExecucao,
                dt_ultima_execucao            AS DtUltimaExecucao,
                dt_proxima_execucao           AS DtProximaExecucao,
                ds_ultimo_erro                AS DsUltimoErro,
                nr_tentativas_falha           AS NrTentativasFalha,
                is_ativo                      AS IsAtivo,
                dt_criacao                    AS DtCriacao,
                dt_atualizacao                AS DtAtualizacao;
            """;

        try
        {
            var parameters = BuildParameters(idEmpresa, null, req, tipo, modo, tz, inicio, horario, modoMensal, cron, proximaExecucao);
            var row = await conn.QuerySingleOrDefaultAsync<AgendamentoCargaRow>(
                new CommandDefinition(sql, parameters, cancellationToken: ct));

            if (row is null)
                return new AgendamentoCargaResult(false, StatusCodes.Status500InternalServerError, null, "Falha ao criar agendamento.");

            return new AgendamentoCargaResult(true, StatusCodes.Status201Created, MapResponse(row), null);
        }
        catch (DbException ex) when (ex.SqlState == "23505")
        {
            return new AgendamentoCargaResult(false, StatusCodes.Status409Conflict, null, "Já existe um agendamento com esse nome para o repositório selecionado.");
        }
        catch (DbException ex) when (ex.SqlState == "23514")
        {
            return new AgendamentoCargaResult(false, StatusCodes.Status400BadRequest, null, "Parâmetros de recorrência inválidos para o banco de dados.");
        }
    }

    public async Task<AgendamentoCargaResult> UpdateAsync(
        DbConnection conn,
        Guid idEmpresa,
        Guid idAgendamento,
        AgendamentoCargaUpsertRequest req,
        CancellationToken ct = default)
    {
        var validation = ValidateAndNormalize(
            req, out var tipo, out var modo, out var tz, out var inicio, out var horario, out var modoMensal, out var cron);
        if (validation is not null)
            return new AgendamentoCargaResult(false, StatusCodes.Status400BadRequest, null, validation);

        if (conn.State != ConnectionState.Open)
            await conn.OpenAsync(ct);

        if (!await RepoBelongsToTenantAsync(conn, req.IdConfiguracaoRepositorio, idEmpresa, ct))
            return new AgendamentoCargaResult(false, StatusCodes.Status400BadRequest, null, "Repositório inválido para a empresa ativa.");

        var proximaExecucao = CalcularProximaExecucao(
            tipo, req.NrIntervalo, req.NrDiaSemana, req.NrDiaMes, req.NrMesAno, modoMensal, inicio, horario, tz, req.IsAtivo);

        const string sql = """
            UPDATE public.tb_agendamentos_carga a
            SET
                id_configuracao_repositorio  = @IdRepo,
                nm_agendamento               = @NmAgendamento,
                ds_tipo_recorrencia          = @DsTipoRecorrencia,
                ds_expressao_cron            = @DsExpressaoCron,
                nr_intervalo                 = @NrIntervalo,
                nr_minuto_hora               = @NrMinutoHora,
                nr_dia_semana                = @NrDiaSemana,
                nr_dia_mes                   = @NrDiaMes,
                nr_mes_ano                   = @NrMesAno,
                ds_modo_recorrencia_mensal   = @DsModoRecorrenciaMensal,
                dt_inicio_execucao           = @DtInicioExecucao,
                tm_horario_execucao          = @TmHorarioExecucao,
                ds_timezone                  = @DsTimezone,
                ds_modo_carga                = @DsModoCarga,
                dt_proxima_execucao          = @DtProximaExecucao,
                is_ativo                     = @IsAtivo
            FROM public.tb_configuracoes_repositorio r
            WHERE a.id_agendamento_carga = @Id
              AND a.id_empresa = @IdEmpresa
              AND r.id_configuracao_repositorio = a.id_configuracao_repositorio
            RETURNING
                a.id_agendamento_carga          AS IdAgendamentoCarga,
                a.id_empresa                    AS IdEmpresa,
                a.id_configuracao_repositorio   AS IdConfiguracaoRepositorio,
                r.nm_repositorio                AS NmRepositorio,
                a.nm_agendamento                AS NmAgendamento,
                a.ds_tipo_recorrencia           AS DsTipoRecorrencia,
                a.ds_expressao_cron             AS DsExpressaoCron,
                a.nr_intervalo                  AS NrIntervalo,
                a.nr_minuto_hora                AS NrMinutoHora,
                a.nr_dia_semana                 AS NrDiaSemana,
                a.nr_dia_mes                    AS NrDiaMes,
                a.nr_mes_ano                    AS NrMesAno,
                a.ds_modo_recorrencia_mensal    AS DsModoRecorrenciaMensal,
                a.dt_inicio_execucao            AS DtInicioExecucao,
                a.tm_horario_execucao           AS TmHorarioExecucao,
                a.ds_timezone                   AS DsTimezone,
                a.ds_modo_carga                 AS DsModoCarga,
                a.ds_status_ultima_execucao     AS DsStatusUltimaExecucao,
                a.dt_ultima_execucao            AS DtUltimaExecucao,
                a.dt_proxima_execucao           AS DtProximaExecucao,
                a.ds_ultimo_erro                AS DsUltimoErro,
                a.nr_tentativas_falha           AS NrTentativasFalha,
                a.is_ativo                      AS IsAtivo,
                a.dt_criacao                    AS DtCriacao,
                a.dt_atualizacao                AS DtAtualizacao;
            """;

        try
        {
            var parameters = BuildParameters(idEmpresa, idAgendamento, req, tipo, modo, tz, inicio, horario, modoMensal, cron, proximaExecucao);
            var row = await conn.QuerySingleOrDefaultAsync<AgendamentoCargaRow>(
                new CommandDefinition(sql, parameters, cancellationToken: ct));

            if (row is null)
                return new AgendamentoCargaResult(false, StatusCodes.Status404NotFound, null, "Agendamento não encontrado.");

            return new AgendamentoCargaResult(true, StatusCodes.Status200OK, MapResponse(row), null);
        }
        catch (DbException ex) when (ex.SqlState == "23505")
        {
            return new AgendamentoCargaResult(false, StatusCodes.Status409Conflict, null, "Já existe um agendamento com esse nome para o repositório selecionado.");
        }
        catch (DbException ex) when (ex.SqlState == "23514")
        {
            return new AgendamentoCargaResult(false, StatusCodes.Status400BadRequest, null, "Parâmetros de recorrência inválidos para o banco de dados.");
        }
    }

    public async Task<bool> DeleteAsync(
        DbConnection conn,
        Guid idEmpresa,
        Guid idAgendamento,
        CancellationToken ct = default)
    {
        if (conn.State != ConnectionState.Open)
            await conn.OpenAsync(ct);

        const string sql = """
            DELETE FROM public.tb_agendamentos_carga
            WHERE id_agendamento_carga = @Id
              AND id_empresa = @IdEmpresa;
            """;

        var affected = await conn.ExecuteAsync(
            new CommandDefinition(sql, new { Id = idAgendamento, IdEmpresa = idEmpresa }, cancellationToken: ct));

        return affected > 0;
    }

    private static async Task<bool> RepoBelongsToTenantAsync(
        DbConnection conn,
        Guid idRepo,
        Guid idEmpresa,
        CancellationToken ct)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM public.tb_configuracoes_repositorio
                WHERE id_configuracao_repositorio = @IdRepo
                  AND id_empresa = @IdEmpresa
            );
            """;

        return await conn.ExecuteScalarAsync<bool>(
            new CommandDefinition(sql, new { IdRepo = idRepo, IdEmpresa = idEmpresa }, cancellationToken: ct));
    }

    private static object BuildParameters(
        Guid idEmpresa,
        Guid? idAgendamento,
        AgendamentoCargaUpsertRequest req,
        string tipo,
        string modo,
        string tz,
        DateTimeOffset? inicio,
        TimeOnly? horario,
        string? modoMensal,
        string? cron,
        DateTimeOffset? proximaExecucao) => new
    {
        Id = idAgendamento,
        IdEmpresa = idEmpresa,
        IdRepo = req.IdConfiguracaoRepositorio,
        NmAgendamento = req.NmAgendamento!.Trim(),
        DsTipoRecorrencia = tipo,
        DsExpressaoCron = cron,
        NrIntervalo = Math.Max(1, req.NrIntervalo),
        NrMinutoHora = tipo == "por_hora" ? (short?)inicio?.Minute : req.NrMinutoHora,
        NrDiaSemana = req.NrDiaSemana,
        NrDiaMes = req.NrDiaMes,
        NrMesAno = req.NrMesAno,
        DsModoRecorrenciaMensal = tipo == "mensal" ? modoMensal : null,
        DtInicioExecucao = inicio,
        TmHorarioExecucao = horario?.ToTimeSpan(),
        DsTimezone = tz,
        DsModoCarga = modo,
        DtProximaExecucao = proximaExecucao,
        IsAtivo = req.IsAtivo
    };

    private static string? ValidateAndNormalize(
        AgendamentoCargaUpsertRequest req,
        out string tipo,
        out string modo,
        out string tz,
        out DateTimeOffset? inicio,
        out TimeOnly? horario,
        out string? modoMensal,
        out string? cron)
    {
        tipo = (req.DsTipoRecorrencia ?? string.Empty).Trim().ToLowerInvariant();
        modo = string.Equals(req.DsModoCarga?.Trim(), "full", StringComparison.OrdinalIgnoreCase)
            ? "full"
            : "incremental";
        tz = string.IsNullOrWhiteSpace(req.DsTimezone) ? "America/Sao_Paulo" : req.DsTimezone.Trim();
        cron = string.IsNullOrWhiteSpace(req.DsExpressaoCron) ? null : req.DsExpressaoCron.Trim();
        inicio = ParseDateTimeOffset(req.DtInicioExecucao, tz);
        horario = ParseTime(req.TmHorarioExecucao);

        modoMensal = (req.DsModoRecorrenciaMensal ?? "dia_mes").Trim().ToLowerInvariant();
        if (modoMensal is not ("dia_mes" or "primeiro_dia_semana" or "ultimo_dia_semana"))
            modoMensal = "dia_mes";

        if (string.IsNullOrWhiteSpace(req.NmAgendamento) || req.NmAgendamento.Trim().Length < 2)
            return "Informe um nome de agendamento válido (mínimo 2 caracteres).";

        if (!TiposRecorrenciaValidos.Contains(tipo))
            return "Tipo de recorrência inválido.";

        return tipo switch
        {
            "nao_repete" when inicio is null =>
                "Informe a data e hora inicial da execução para agendamento único.",
            "por_hora" when req.NrIntervalo < 1 || inicio is null =>
                "Para recorrência por hora, informe o intervalo (>= 1) e a data/hora inicial.",
            "semanal" when req.NrDiaSemana is null or < 0 or > 6 || inicio is null =>
                "Informe o dia da semana (0 a 6) e a data/hora inicial.",
            "mensal" when modoMensal == "dia_mes" && (req.NrDiaMes is null or < 1 or > 31 || horario is null) =>
                "Informe o dia do mês (1 a 31) e o horário de execução.",
            "mensal" when modoMensal is "primeiro_dia_semana" or "ultimo_dia_semana"
                          && (req.NrDiaSemana is null or < 0 or > 6 || horario is null) =>
                "Informe o dia da semana (0 a 6) e o horário de execução.",
            "anual" when req.NrMesAno is null or < 1 or > 12 || req.NrDiaMes is null or < 1 or > 31 || horario is null =>
                "Informe o dia/mês e o horário de execução para recorrência anual.",
            "cron" when cron is null =>
                "Informe a expressão cron.",
            _ => null
        };
    }

    private static DateTimeOffset? ParseDateTimeOffset(string? raw, string timezoneId)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        if (DateTimeOffset.TryParse(raw.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var dto))
            return dto.ToUniversalTime();

        if (DateTime.TryParse(raw.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
        {
            var tz = ResolveTimeZone(timezoneId);
            var local = DateTime.SpecifyKind(dt, DateTimeKind.Unspecified);
            return new DateTimeOffset(local, tz.GetUtcOffset(local)).ToUniversalTime();
        }
        return null;
    }

    private static TimeOnly? ParseTime(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        string[] formats = ["HH:mm", "H:mm", "HH:mm:ss", "H:mm:ss"];
        return TimeOnly.TryParseExact(value.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)
            ? t
            : null;
    }

    private static string? FormatTimeSpan(TimeSpan? ts) =>
        ts.HasValue
            ? TimeOnly.FromTimeSpan(ts.Value).ToString("HH:mm", CultureInfo.InvariantCulture)
            : null;

    private static DateTimeOffset? CalcularProximaExecucao(
        string tipo,
        int intervalo,
        short? diaSemana,
        short? diaMes,
        short? mesAno,
        string? modoMensal,
        DateTimeOffset? inicioUtc,
        TimeOnly? horario,
        string timezoneId,
        bool isAtivo)
    {
        if (!isAtivo || tipo is "manual" or "cron")
            return null;

        var tz = ResolveTimeZone(timezoneId);
        var nowUtc = DateTimeOffset.UtcNow;
        var nowLocal = TimeZoneInfo.ConvertTime(nowUtc, tz);

        if (tipo == "nao_repete")
            return inicioUtc;

        if (tipo == "por_hora")
        {
            var stepHours = Math.Max(1, intervalo);
            var cursor = TimeZoneInfo.ConvertTime(inicioUtc ?? nowUtc, tz);
            while (cursor <= nowLocal)
                cursor = cursor.AddHours(stepHours);

            return new DateTimeOffset(cursor.DateTime, tz.GetUtcOffset(cursor.DateTime)).ToUniversalTime();
        }

        if (tipo == "semanal")
        {
            var targetDow = (DayOfWeek)Math.Clamp((int)(diaSemana ?? 1), 0, 6);
            var startLocal = TimeZoneInfo.ConvertTime(inicioUtc ?? nowUtc, tz);
            var horaStart = TimeOnly.FromDateTime(startLocal.DateTime);

            var deltaDays = ((int)targetDow - (int)nowLocal.DayOfWeek + 7) % 7;
            var candidate = nowLocal.Date.AddDays(deltaDays).Add(horaStart.ToTimeSpan());
            if (candidate <= nowLocal.DateTime)
                candidate = candidate.AddDays(7);

            return new DateTimeOffset(candidate, tz.GetUtcOffset(candidate)).ToUniversalTime();
        }

        var hora = horario ?? new TimeOnly(8, 0);

        if (tipo == "mensal")
        {
            var mode = (modoMensal ?? "dia_mes").ToLowerInvariant();
            var candidate = ResolveMonthlyCandidate(nowLocal.Year, nowLocal.Month, mode, diaMes, diaSemana, hora);
            if (candidate <= nowLocal.DateTime)
            {
                var nextMonth = new DateTime(nowLocal.Year, nowLocal.Month, 1).AddMonths(1);
                candidate = ResolveMonthlyCandidate(nextMonth.Year, nextMonth.Month, mode, diaMes, diaSemana, hora);
            }
            return new DateTimeOffset(candidate, tz.GetUtcOffset(candidate)).ToUniversalTime();
        }

        if (tipo == "anual")
        {
            var m = Math.Clamp((int)(mesAno ?? 1), 1, 12);
            var d = Math.Clamp((int)(diaMes ?? 1), 1, DateTime.DaysInMonth(nowLocal.Year, m));
            var candidate = new DateTime(nowLocal.Year, m, d).Add(hora.ToTimeSpan());
            if (candidate <= nowLocal.DateTime)
            {
                var nextYear = nowLocal.Year + 1;
                var dNext = Math.Clamp(d, 1, DateTime.DaysInMonth(nextYear, m));
                candidate = new DateTime(nextYear, m, dNext).Add(hora.ToTimeSpan());
            }
            return new DateTimeOffset(candidate, tz.GetUtcOffset(candidate)).ToUniversalTime();
        }

        return null;
    }

    private static DateTime ResolveMonthlyCandidate(
        int year,
        int month,
        string mode,
        short? diaMes,
        short? diaSemana,
        TimeOnly hora)
    {
        var targetDow = (DayOfWeek)Math.Clamp((int)(diaSemana ?? 1), 0, 6);
        if (mode == "primeiro_dia_semana")
        {
            var first = new DateTime(year, month, 1);
            var delta = ((int)targetDow - (int)first.DayOfWeek + 7) % 7;
            return first.AddDays(delta).Add(hora.ToTimeSpan());
        }

        if (mode == "ultimo_dia_semana")
        {
            var last = new DateTime(year, month, DateTime.DaysInMonth(year, month));
            var delta = ((int)last.DayOfWeek - (int)targetDow + 7) % 7;
            return last.AddDays(-delta).Add(hora.ToTimeSpan());
        }

        var day = Math.Clamp((int)(diaMes ?? 1), 1, DateTime.DaysInMonth(year, month));
        return new DateTime(year, month, day).Add(hora.ToTimeSpan());
    }

    private static TimeZoneInfo ResolveTimeZone(string timezoneId)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(timezoneId); }
        catch { return TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo"); }
    }

    private static AgendamentoCargaResponse MapResponse(AgendamentoCargaRow r) => new(
        IdAgendamentoCarga: r.IdAgendamentoCarga,
        IdEmpresa: r.IdEmpresa,
        IdConfiguracaoRepositorio: r.IdConfiguracaoRepositorio,
        NmRepositorio: r.NmRepositorio,
        NmAgendamento: r.NmAgendamento,
        DsTipoRecorrencia: r.DsTipoRecorrencia,
        DsExpressaoCron: r.DsExpressaoCron,
        NrIntervalo: r.NrIntervalo,
        NrMinutoHora: r.NrMinutoHora,
        NrDiaSemana: r.NrDiaSemana,
        NrDiaMes: r.NrDiaMes,
        NrMesAno: r.NrMesAno,
        DsModoRecorrenciaMensal: r.DsModoRecorrenciaMensal,
        DtInicioExecucao: r.DtInicioExecucao,
        TmHorarioExecucao: FormatTimeSpan(r.TmHorarioExecucao),
        DsTimezone: r.DsTimezone,
        DsModoCarga: r.DsModoCarga,
        DsStatusUltimaExecucao: r.DsStatusUltimaExecucao,
        DtUltimaExecucao: r.DtUltimaExecucao,
        DtProximaExecucao: r.DtProximaExecucao,
        DsUltimoErro: r.DsUltimoErro,
        NrTentativasFalha: r.NrTentativasFalha,
        IsAtivo: r.IsAtivo,
        DtCriacao: r.DtCriacao,
        DtAtualizacao: r.DtAtualizacao
    );
}