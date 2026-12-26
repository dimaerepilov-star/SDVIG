namespace Sdvig;

public record Command(string Type, int Id = 0, int Rev = 0, string Text = "", Part[]? Parts = null, Controls? Input = null,
    bool Take = false, Part? Pointer = null, bool Modern = false, int Line = 0, int Tile = -1, int Gate = 0, Transfer? Stock = null,
    string? Network = null, string? OperationId = null, [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] AtlasRequest? Atlas=null);

public sealed record OperationReceipt(string Request,int PlayerId,string Action,long Wallet,long Delta,int Revision,int ItemId);

public static class Commands
{
    static bool ValidName(string text, int limit) =>
        text.Length > 0 && text.Length <= limit && text.All(c => char.IsLetterOrDigit(c) || " -_.".Contains(c));

    public static string? Apply(World w, Player p, Command cmd)
    {
        if(p.Watching!=0 && cmd is not {Type:"coop",Text:"watch" or "leaveWatch"})return "Наблюдателю доступен только просмотр.";
        string text = cmd.Text?.Trim() ?? "";
        if(p.NeedsCharacter && cmd.Type!="rename")return "Сначала создайте нового персонажа.";
        if(cmd.Type=="atlas")return UI06Atlas.Apply(w,p,text,cmd.Atlas);
        if(w.Rules!=null && !UI06Atlas.Member(p) &&
            (cmd.Type is "garageFund" or "garageCancel" or "garageFinish" or "expandWarehouse" or "upgrade" or
                "save" or "removePlan" or "accept" or "driver" || !cmd.Modern && cmd.Type is "edit" or "reset" or "load"))
            return "Для общего действия вернитесь в состав кампании.";
        if(cmd.Type=="coop")return UI05Coop.Apply(w,p,cmd);
        if(cmd.Type?.StartsWith("storage",StringComparison.Ordinal)==true)return UI05Storage.Apply(w,p,cmd);
        if(cmd.Type=="garageFund" && cmd.Stock?.Code!="rubles" && w.Locker!=null && !UI05Storage.Allowed(w.Locker,p,4))
            return "Нет права расходовать общие материалы.";
        // Session persists a successful campaign command before returning its receipt.
        if(cmd.Type=="saveWorld")
            return w.Rules!=null && (p.Zone==0 || p.Zone==Yard17.HomeId) ? null : "Сохранить мир можно только на базе.";
        if(cmd.Type=="duty")return w.Duty.Deliver(w,p,cmd);
        if(cmd.Type=="claimDistrictReward")return DistrictJobs.ClaimReward(w,p,cmd.Id,text);
        if(cmd.Type is "jump" or "crouch" or "prone")return Locomotion.Request(w,p,cmd);
        if(cmd.Type is "travel" or "driver" or "garageFund" or "garageCancel" or "garageFinish")return Routes.Book(w,p,cmd);
        if (w.InYard(p.Zone) && cmd.Type != "rename") return Yard17.Apply(w,p,cmd);
        if (cmd.Type=="home" && w.Home!=null && p.Zone==0)
        {
            w.JoinYard(p);
            return null;
        }
        if (cmd.Type=="search")return Salvage.Search(w,p,cmd.Id,cmd.Tile,text);
        if (cmd.Type is "extract" or "heal" or "cancel" or "interact" or "drop" or "drag")
            return FieldActions.Command(w,p,cmd);
        if (p.Zone>0 && (p.Down||p.Action!=null) && cmd.Type is not ("input" or "return"))
            return "Действие сейчас недоступно.";
        if (cmd.Type=="loot")return Salvage.Apply(w,p,cmd);
        if (cmd.Type is "turn" or "startLine")
            return w.Rules!=null?"Линии отключены.":SortingLine.Operate(w,p,cmd);
        if (cmd.Type == "openGate")
        {
            if (p.Zone <= 0 || p.Zone != cmd.Id) return "Ворота открываются только в цехе.";
            var sector = w.Maps[p.Zone];
            if (sector.NearGate(p) is not { } gate || gate.Id != cmd.Gate)
                return "Подойдите к закрытым воротам.";
            if (sector.RoomAt(p.X,p.Z) != gate.Release) return $"Откройте ворота со стороны цеха {gate.Release:00}.";
            sector.Blocks.RemoveAll(b => b.Gate == gate.Id);
            w.Report($"{p.Name} открыл проезд между цехами {gate.A:00} и {gate.B:00}.");
            foreach (var member in w.Players.Values.Where(m => m.Zone == sector.Id || m.Accepted.Contains(sector.Id)))
                if (w.Online.Contains(member.Id)) w.Notices.Add(new(member.Id, $"Проезд {gate.A:00} – {gate.B:00} открыт.", "ok"));
            return null;
        }
        if (cmd.Type == "input" && cmd.Input != null)
        {
            p.Input(cmd.Input);
            return null;
        }
        if (cmd.Type == "reload" && p.Zone != 0 && cmd.Id == p.Zone)
        {
            if (p.Down || p.Action!=null)return "Действие сейчас недоступно.";
            if (p.Reload <= 0 && p.Ammo < p.MaxAmmo)
            {
                if(!FieldSupply.CanUse(p))return "Нет подходящего запаса в рюкзаке.";
                w.StartReload(p);
            }
            return null;
        }
        if (cmd.Type == "return" && p.Zone != 0)
        {
            w.Return(p, false,p.Down);
            return null;
        }
        if (p.Zone != 0 && !w.InYard(p.Zone)) return "Это действие доступно на базе.";
        int revision = cmd.Modern ? LoadoutDraft.Revision(w,p) : w.Revision;
        var draw=LoadoutDraft.Table(w,p);
        if ((cmd.Type is "edit" or "fit" or "equip" or "load" or "save" or "reset" || cmd.Take) && cmd.Rev != revision)
            return "Напарник уже изменил общую сборку. Повторите действие.";
        switch (cmd.Type)
        {
            case "expandStash":
            case "expandWarehouse":
            case "claimReturn":return BaseStorage.Apply(w,p,cmd);
            case "errand":return Career.Errand(w,p,cmd);
            case "orders":return ShiftOrders.Change(w,p,cmd);
            case "rename":
                if (!ValidName(text, 16)) return "Имя до 16 символов. Используйте буквы, цифры и пробелы.";
                if (w.Players.Values.Any(other => other.Id != p.Id && other.Name.Equals(text, StringComparison.OrdinalIgnoreCase)))
                    return "Это имя уже занято.";
                p.Name = text;p.NeedsCharacter=false;
                break;
            case "fit":
                if (!cmd.Modern) return "Выберите оружейную.";
                var match = Armory.Fit(draw, w.Research, cmd.Id, text,w.Home!=null);
                if (match.Preview == null) return match.Reason;
                LoadoutDraft.Change(w,p,true, Armory.FromKeys(match.Preview));
                break;
            case "edit":
                if (cmd.Parts == null) return "Нет данных сборки.";
                if (cmd.Modern)
                {
                    if (Armory.Validate(cmd.Parts, w.Research) is { } issue) return issue;
                    LoadoutDraft.Change(w,p,true, cmd.Parts);
                    break;
                }
                if (Workshop.Validate(cmd.Parts) is { } problem) return problem;
                if (cmd.Parts.Any(p => p.Kind is "arc" or "stasis" && !w.Research.Contains(p.Kind)))
                    return "Сначала доставьте этот комплект на базу.";
                LoadoutDraft.Change(w,p,false, cmd.Parts);
                break;
            case "equip":
                if(w.Rules!=null && cmd.Modern)return LoadoutDraft.Confirm(w,p,cmd.Stock);
                w.Equip(p, cmd.Modern);
                w.Notices.Add(new(p.Id, "Снаряжение обновлено.", "ok"));
                break;
            case "reset":
                if(cmd.Modern && LoadoutDraft.Issued(p.Gear))return "Базовая выдача не изменяется.";
                LoadoutDraft.Change(w,p,cmd.Modern, (cmd.Modern ? p.Gear : p.Pack).ToArray());
                break;
            case "save":
                if (!ValidName(text, 24)) return "Назовите чертёж. До 24 букв, цифр или пробелов.";
                if (w.Library.Count >= 12) return "В библиотеке 12 чертежей. Освободите одно место.";
                if (w.Library.Any(b => b.Title.Equals(text, StringComparison.OrdinalIgnoreCase))) return "Чертёж с таким названием уже есть.";
                w.Library.Insert(0, new(w.NextPlan++, text, p.Name, (cmd.Modern ? draw : w.Bench).ToArray()));
                w.Report($"{p.Name} сохранил чертёж «{text}».");
                w.Notices.Add(new(p.Id, "Чертёж доступен всей смене.", "ok"));
                break;
            case "load":
                if (w.Library.FirstOrDefault(b => b.Id == cmd.Id) is not { } plan) return "Чертёж не найден.";
                if (Armory.IsModern(plan.Parts) != cmd.Modern) return "Выберите подходящий редактор.";
                LoadoutDraft.Change(w,p,cmd.Modern, plan.Parts.ToArray());
                break;
            case "removePlan":
                if (w.Library.RemoveAll(b => b.Id == cmd.Id) == 0) return "Чертёж не найден.";
                break;
            case "upgrade":
                if (w.BaseLevel >= 5) return "Мастерская улучшена полностью.";
                if (w.Balance < w.UpgradeCost) return $"В кассе не хватает {Rubles.Format(w.UpgradeCost-w.Balance)}";
                w.Balance -= w.UpgradeCost;
                w.BaseLevel++;
                w.Report($"{p.Name} улучшил мастерскую до уровня {w.BaseLevel}. Расход {Rubles.Format(w.UpgradeCost-10*Rubles.Unit)}");
                break;
            case "skill":
                if (!p.Progress.Spend(text)) return "Проверьте свободные очки и уровень навыка.";
                break;
            case "perk":
                if (!Progress.Perks.Any(x => x.Key == text && x.Wins <= p.Progress.Wins))
                    return "Нужно выполнить ещё несколько контрактов.";
                p.Progress.Perk = text;
                break;
            case "support":
                return w.Rules!=null?"Поддержка старого сектора недоступна.":w.Support(p, cmd.Id);
            case "accept":
            case "deploy":
                if(w.Rules!=null)return cmd.Type=="accept"?DistrictJobs.Accept(w,p,cmd.Id):"Выбери район в гараже.";
                if (cmd.Id <= 0 || !w.Maps.TryGetValue(cmd.Id, out var map) || map.Region!=0 || map.Complete)
                    return "Этот контракт уже закрыт.";
                if (!p.Accepted.Contains(map.Id)) p.Accepted.Add(map.Id);
                if (cmd.Type == "deploy")
                {
                    if (cmd.Take) w.Equip(p, cmd.Modern);
                    w.Enter(p, map);
                }
                break;
            case "range":
                if(w.Rules!=null){LoadoutDraft.Trial(w,p,cmd.Take,cmd.Modern);return null;}
                if (cmd.Take) w.Equip(p, cmd.Modern);
                w.Enter(p, w.Maps[-1]);
                break;
            default:
                return "Неизвестная команда.";
        }
        w.Changed = true;
        return null;
    }
}
