using UnityEngine;

namespace HoopsFPS
{
    /// <summary>Rule-free shootaround, optionally with a practice defender.</summary>
    public class SandboxMode : IGameMode
    {
        readonly bool _withDefender;
        public string Id => _withDefender ? "sandbox-defense" : "sandbox";
        public string Label => _withDefender ? "Practice vs Defender" : "Sandbox Shootaround";

        public SandboxMode(bool withDefender) => _withDefender = withDefender;

        public void Setup(ModeWorld w, ModeManager m)
        {
            HudState.Reset();
            w.player.ResetToSpawn();
            w.ball.ResetTo(GameConfig.I.ball.spawn);
            w.teammate.SetActive(true);
            w.teammate.ResetToSpawn();
            w.teammate.Opponents = System.Array.Empty<string>();
            w.defender1.SetActive(_withDefender);
            w.defender1.SetCompetitive(false);
            if (_withDefender) w.defender1.ResetToSpawn();
            w.defender2.SetActive(false);
        }

        public void Teardown(ModeWorld w) { }
    }

    /// <summary>
    /// 1v1 vs the defender, first to target. Check-ball after makes
    /// (make-it-take-it), live role flips on rebounds/steals.
    /// </summary>
    public class Match1v1 : IGameMode
    {
        public string Id => "match-1v1";
        public string Label => $"1v1 Match · First to {GameConfig.I.match.targetScore}";

        ModeWorld _w;
        ModeManager _m;
        int _you, _opp;
        string _offense;
        bool _live;

        public void Setup(ModeWorld w, ModeManager m)
        {
            _w = w;
            _m = m;
            HudState.Reset();
            _you = 0;
            _opp = 0;
            _offense = Actors.Player;

            w.player.ResetToSpawn();
            w.teammate.SetActive(false);
            w.teammate.Opponents = System.Array.Empty<string>();
            w.defender1.SetActive(true);
            w.defender1.ResetToSpawn();
            w.defender1.SetCompetitive(true);
            w.defender2.SetActive(false);
            SyncHud();

            GameEvents.Scored += OnScored;
            GameEvents.Grabbed += OnGrabbed;
            Check();
        }

        public void Teardown(ModeWorld w)
        {
            GameEvents.Scored -= OnScored;
            GameEvents.Grabbed -= OnGrabbed;
            HudState.MatchActive = false;
            w.defender1.SetRole(DefenderRole.Defense);
            w.defender1.SetCompetitive(false);
        }

        void Check()
        {
            _live = false;
            _w.ball.ResetTo(GameConfig.I.match.checkSpot);
            _w.defender1.SetRole(_offense == _w.defender1.Id ? DefenderRole.Offense : DefenderRole.Defense);
        }

        void OnScored(int points, bool swish, string by)
        {
            if (by == Actors.Player) _you += points;
            else if (by == _w.defender1.Id) _opp += points;
            SyncHud();

            int target = GameConfig.I.match.targetScore;
            if (_you >= target) { _m.EndMode($"YOU WIN {_you} – {_opp}"); return; }
            if (_opp >= target) { _m.EndMode($"OPPONENT WINS {_opp} – {_you}"); return; }

            _offense = GameConfig.I.match.makeItTake
                ? by
                : by == Actors.Player ? _w.defender1.Id : Actors.Player;
            Check();
        }

        void OnGrabbed(string holder)
        {
            if (!_live && holder == _offense) { _live = true; return; }
            if (holder != _offense && (holder == Actors.Player || holder == _w.defender1.Id))
            {
                _offense = holder; // live change of possession: play it where it is
                _live = true;
                _w.defender1.SetRole(_offense == _w.defender1.Id ? DefenderRole.Offense : DefenderRole.Defense);
            }
        }

        void SyncHud()
        {
            HudState.MatchActive = true;
            HudState.MatchYou = _you;
            HudState.MatchOpp = _opp;
            HudState.MatchTarget = GameConfig.I.match.targetScore;
        }
    }

    /// <summary>
    /// 2v2: you + teammate vs both defenders. Marks (def1→you, def2→teammate),
    /// rebound-winner carries on away offense while the other spaces, teammate
    /// drops into help defense.
    /// </summary>
    public class Match2v2 : IGameMode
    {
        public string Id => "match-2v2";
        public string Label => $"2v2 Match · First to {GameConfig.I.match.targetScore}";

        ModeWorld _w;
        ModeManager _m;
        int _you, _opp;
        bool _offenseHome = true;
        DefenderAI _carrier;
        bool _live;

        public void Setup(ModeWorld w, ModeManager m)
        {
            _w = w;
            _m = m;
            HudState.Reset();
            _you = 0;
            _opp = 0;
            _offenseHome = true;
            _carrier = null;

            w.player.ResetToSpawn();
            w.teammate.SetActive(true);
            w.teammate.ResetToSpawn();
            w.teammate.Opponents = new[] { w.defender1.Id, w.defender2.Id };
            foreach (var d in new[] { w.defender1, w.defender2 })
            {
                d.SetActive(true);
                d.ResetToSpawn();
                d.SetCompetitive(true);
            }
            SyncHud();

            GameEvents.Scored += OnScored;
            GameEvents.Grabbed += OnGrabbed;
            Check();
        }

        public void Teardown(ModeWorld w)
        {
            GameEvents.Scored -= OnScored;
            GameEvents.Grabbed -= OnGrabbed;
            HudState.MatchActive = false;
            w.teammate.Opponents = System.Array.Empty<string>();
            foreach (var d in new[] { w.defender1, w.defender2 })
            {
                d.SetRole(DefenderRole.Defense);
                d.SetCompetitive(false);
            }
        }

        bool IsHome(string id) => id == Actors.Player || id == _w.teammate.Id;
        bool IsAway(string id) => id == _w.defender1.Id || id == _w.defender2.Id;

        void Check()
        {
            _live = false;
            _w.ball.ResetTo(GameConfig.I.match.checkSpot);
            ApplyRoles();
        }

        void ApplyRoles()
        {
            if (_offenseHome)
            {
                _w.defender1.SetRole(DefenderRole.Defense);
                _w.defender2.SetRole(DefenderRole.Defense);
            }
            else
            {
                var carrier = _carrier ?? _w.defender1;
                var other = carrier == _w.defender1 ? _w.defender2 : _w.defender1;
                carrier.SetRole(DefenderRole.Offense);
                other.SetRole(DefenderRole.Support);
            }
        }

        void OnScored(int points, bool swish, string by)
        {
            if (IsHome(by)) _you += points;
            else if (IsAway(by)) _opp += points;
            SyncHud();

            int target = GameConfig.I.match.targetScore;
            if (_you >= target) { _m.EndMode($"YOUR TEAM WINS {_you} – {_opp}"); return; }
            if (_opp >= target) { _m.EndMode($"OPPONENTS WIN {_opp} – {_you}"); return; }

            bool scorerHome = IsHome(by);
            _offenseHome = GameConfig.I.match.makeItTake ? scorerHome : !scorerHome;
            if (!_offenseHome && IsAway(by))
                _carrier = by == _w.defender1.Id ? _w.defender1 : _w.defender2;
            Check();
        }

        void OnGrabbed(string holder)
        {
            bool home = IsHome(holder);
            bool away = IsAway(holder);
            if (!home && !away) return;

            if (away) _carrier = holder == _w.defender1.Id ? _w.defender1 : _w.defender2;
            if (!_live && home == _offenseHome)
            {
                _live = true;
                ApplyRoles();
                return;
            }
            if (home != _offenseHome)
            {
                _offenseHome = home;
                _live = true;
            }
            ApplyRoles();
        }

        void SyncHud()
        {
            HudState.MatchActive = true;
            HudState.MatchYou = _you;
            HudState.MatchOpp = _opp;
            HudState.MatchTarget = GameConfig.I.match.targetScore;
        }
    }
}
