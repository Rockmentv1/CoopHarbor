using System;
using System.Collections.Generic;
using System.Linq;
namespace Rockmen {
public static class AsaCatalog {
 public const string Gus="GameUserSettings.ini", Game="Game.ini", Mode="/Script/ShooterGame.ShooterGameMode";
 public const string Extra="Пользовательские настройки", Structured="Переопределения • списки и индексы";
 static readonly string[] LegacyKeys={"ActiveTotalConversion","DestroyUnconnectedWaterPipes","AllowedCheatersURL","bAllowFlyerSpeedLeveling"};
 static readonly string[] DangerKeys={"AutoDestroyDecayedDinos","DestroyTamesOverTheSoftTameLimit","DestroyTamesOverLevelClamp","DontRestoreBackup","AutoDestroyOldStructuresMultiplier","OnlyAutoDestroyCoreStructures","FastDecayUnsnappedCoreStructures","ServerAutoForceRespawnWildDinosInterval","TribeMergeAllowed","AutoSavePeriodMinutes"};
 public static readonly string[] StructuredKeys={"ConfigAddNPCSpawnEntriesContainer","ConfigOverrideItemCraftingCosts","ConfigOverrideItemMaxQuantity","ConfigOverrideNPCSpawnEntriesContainer","ConfigOverrideSupplyCrateItems","ConfigSubtractNPCSpawnEntriesContainer","DinoClassDamageMultipliers","DinoClassResistanceMultipliers","DinoSpawnWeightMultipliers","EngramEntryAutoUnlocks","HarvestResourceItemAmountClassMultipliers","LevelExperienceRampOverrides","NPCReplacements","OverrideEngramEntries","OverrideNamedEngramEntries","OverridePlayerLevelEngramPoints","TamedDinoClassDamageMultipliers","TamedDinoClassResistanceMultipliers"};
 public static readonly string[] IndexBases={"ItemStatClamps","PerLevelStatsMultiplier_Player","PerLevelStatsMultiplier_DinoTamed","PerLevelStatsMultiplier_DinoTamed_Add","PerLevelStatsMultiplier_DinoTamed_Affinity","PerLevelStatsMultiplier_DinoWild","PlayerBaseStatMultipliers","MutagenLevelBoost","MutagenLevelBoost_Bred"};
 static readonly string[] StructLabels={"Добавление мест появления существ","Стоимость изготовления","Размер стопки отдельных предметов","Замена набора точек появления","Содержимое контейнеров","Исключение точек появления","Урон по классам существ","Сопротивление по классам существ","Веса появления существ","Автоизучение энграмм","Добыча отдельных ресурсов","Кривая опыта по уровням","Замена видов существ","Правила энграмм по индексу","Правила энграмм по имени","Очки энграмм по уровням","Урон приручённых по видам","Сопротивление приручённых по видам"};
 public static bool IsIndex(string k){return k!=null && IndexBases.Any(b=>System.Text.RegularExpressions.Regex.IsMatch(k, "^"+System.Text.RegularExpressions.Regex.Escape(b)+@"\[[0-9]{1,3}\]$",System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant));}
 static readonly HashSet<string> Multi=new HashSet<string>(StructuredKeys.Concat(new[]{"ExcludeItemIndices","PreventBreedingForClassNames","PreventDinoTameClassNames","PreventTransferForClassNames"}),StringComparer.OrdinalIgnoreCase);
 public static bool IsMulti(string file,string section,string key){return file==Game&&String.Equals(section,Mode,StringComparison.OrdinalIgnoreCase)&&Multi.Contains(key);}
 public static bool IsSecret(string k){return k.IndexOf("password",StringComparison.OrdinalIgnoreCase)>=0||k.IndexOf("token",StringComparison.OrdinalIgnoreCase)>=0||k.IndexOf("secret",StringComparison.OrdinalIgnoreCase)>=0||k.IndexOf("credential",StringComparison.OrdinalIgnoreCase)>=0||k.IndexOf("apikey",StringComparison.OrdinalIgnoreCase)>=0||k.IndexOf("webhook",StringComparison.OrdinalIgnoreCase)>=0||k.Trim().Equals("key",StringComparison.OrdinalIgnoreCase);}
 public static string Reason(string key,string category){
  if(IsSecret(key))return "Секрет. В этом окне значение не показывается.";
  if(key.Equals("SessionName",StringComparison.OrdinalIgnoreCase)||key.Equals("Port",StringComparison.OrdinalIgnoreCase)||key.Equals("RCONPort",StringComparison.OrdinalIgnoreCase)||key.Equals("RCONEnabled",StringComparison.OrdinalIgnoreCase))return "Управляется профилем сервера или настройками сети.";
  if(key.EndsWith("URL",StringComparison.OrdinalIgnoreCase)||key.Equals("UseExclusiveList",StringComparison.OrdinalIgnoreCase)||key.Equals("AllowSharedConnections",StringComparison.OrdinalIgnoreCase))return "Внешний источник данных или контроль доступа. Только просмотр.";
  if(category=="Устаревшие"||LegacyKeys.Contains(key,StringComparer.OrdinalIgnoreCase))return "Справочник отмечает как устаревшее или относящееся к ASE. Не добавляется в ASA.";
  return null;
 }
 public static string Note(string key,string category){
  if(DangerKeys.Contains(key,StringComparer.OrdinalIgnoreCase))return "Влияет на автоматическое сохранение, удаление или состояние мира. Проверьте копию до запуска.";
  if(category=="Перенос между картами")return "Действует вместе с настройками второй карты кластера.";
  if(category=="Ragnarok"||key.IndexOf("Genesis",StringComparison.OrdinalIgnoreCase)>=0||key.IndexOf("Fjordur",StringComparison.OrdinalIgnoreCase)>=0||key.IndexOf("Hexagon",StringComparison.OrdinalIgnoreCase)>=0)return "Зависит от карты и версии игры.";
  if(category==Structured)return "Расширенная запись Unreal INI. Состав и совместимость значения проверяет игра.";
  return "Из каталога менеджера 3.8.2.7. Применимость зависит от сборки ASA.";
 }
 static void AddList(List<IniOption> dest,string raw,string file) {
  string group="";foreach(string line in raw.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
   if(line.StartsWith("#")){group=line.Substring(1);continue;}
   int p=line.IndexOf(':'),s=line.IndexOf('|');string key=line.Substring(0,p),type=line.Substring(p+1,s-p-1);
   string section=file==Game?Mode:key=="SessionName"||key=="Port"?"SessionSettings":key=="Message"||key=="Duration"?"MessageOfTheDay":group=="Ragnarok"?"Ragnarok":"ServerSettings";
   var o=Make(file,section,group,key,line.Substring(s+1),type=="f"?"number":type=="i"?"integer":type=="b"?"bool":"text");dest.Add(o);
  }
 }
 public static IniOption Make(string f,string s,string g,string k,string l,string t){string why=Reason(k,g);return new IniOption{File=f,Section=s,Group=g,Key=k,Label=l,Type=t,Locked=why!=null,Reason=why??"",Note=Note(k,g),Value="",Original="",Multiple=IsMulti(f,s,k)};}
 public static List<IniOption> Create(){var r=new List<IniOption>();AddList(r,GusData,Gus);AddList(r,GameData,Game);for(int j=0;j<StructuredKeys.Length;j++)r.Add(Make(Game,Mode,Structured,StructuredKeys[j],StructLabels[j],StructuredKeys[j]=="OverridePlayerLevelEngramPoints"?"integer":"tuple"));return r;}
 const string GusData=@"#Основное
ServerAdminPassword:t|Пароль администратора
ServerPassword:t|Пароль входа
SpectatorPassword:t|Пароль наблюдателя
SessionName:t|Название сервера
Port:i|Игровой порт
#Сервер
ActiveTotalConversion:t|Идентификатор полной конверсии
AdminLogging:b|Журнал команд администратора
AllowSharedConnections:b|Общие подключения
AutoSavePeriodMinutes:f|Период автосохранения, мин
BanListURL:t|Источник списка блокировок
CustomDynamicConfigUrl:t|Источник динамической конфигурации
CustomLiveTuningUrl:t|Источник оперативных настроек
KickIdlePlayersPeriod:f|Тайм-аут бездействия, с
NPCNetworkStasisRangeScalePlayerCountStart:i|Начальный порог игроков для сетевого стазиса
NPCNetworkStasisRangeScalePlayerCountEnd:i|Конечный порог игроков для сетевого стазиса
NPCNetworkStasisRangeScalePercentEnd:f|Конечная доля дальности сетевого стазиса
ServerAutoForceRespawnWildDinosInterval:f|Интервал возрождения диких существ, с
ServerCrosshair:b|Прицел
ServerForceNoHUD:b|Скрыть интерфейс
ServerHardcore:b|Хардкор
BadWordListURL:t|Источник списка запрещённых слов
BadWordWhiteListURL:t|Источник исключений фильтра слов
AdminListURL:t|Источник списка администраторов
bFilterCharacterNames:b|Фильтр имён персонажей
AllowedCheatersURL:t|Источник списка привилегированных игроков
DontRestoreBackup:b|Отключить автоматическое восстановление
EnableAFKKickPlayerCountPercent:f|Порог заполнения для отключения за бездействие
ServerEnableMeshChecking:b|Проверка геометрии
UpdateAllowedCheatersInterval:f|Интервал обновления списка прав
UseExclusiveList:b|Пускать только по списку
StartTimeHour:i|Начальный час
ImplantSuicideCD:i|Перезарядка действия импланта
#Удалённое управление
RCONEnabled:b|Разрешить RCON
RCONPort:i|Порт RCON
RCONServerGameLogBuffer:f|Буфер игрового журнала RCON
#Игровой процесс
AllowHideDamageSourceFromLogs:b|Скрытие источника урона в журналах
AllowHitMarkers:b|Маркеры попаданий
AllowMultipleAttachedC4:b|Несколько прикреплённых зарядов C4
AllowTekSuitPowersInGenesis:b|Возможности TEK-костюма на Genesis
AllowThirdPersonPlayer:b|Вид от третьего лица
AlwaysNotifyPlayerLeft:b|Сообщать о выходе игрока
ClampItemSpoilingTimes:b|Ограничить время порчи предметов
DifficultyOffset:f|Базовая сложность мира
DisablePvEGamma:b|Запрет настройки гаммы в PvE
DontAlwaysNotifyPlayerJoined:b|Не всегда сообщать о входе
EnablePvPGamma:b|Настройка гаммы в PvP
MaxHexagonsPerCharacter:i|Предел гексагонов у персонажа
OverrideOfficialDifficulty:f|Переопределение сложности
PreventOfflinePvP:b|Защита от PvP вне сети
PreventOfflinePvPInterval:f|Задержка защиты вне сети
PreventSpawnAnimations:b|Отключить анимацию появления
serverPVE:b|Режим PvE
ShowFloatingDamageText:b|Числа урона над целью
UseFjordurTraversalBuff:b|Эффект перемещения Fjordur
XPMultiplier:f|Получение опыта
EnableMeshBitingProtection:b|Защита от укусов сквозь геометрию
#Чат и сообщения
globalVoiceChat:b|Глобальный голосовой чат
ProximityChat:b|Чат по расстоянию
bFilterChat:b|Фильтрация чата
ChatLogFileSplitIntervalSeconds:i|Интервал разделения файлов чата, с
ChatLogFlushIntervalSeconds:i|Интервал записи чата на диск, с
ChatLogMaxAgeInDays:i|Срок хранения журнала чата, дней
LogChatMessages:b|Записывать сообщения чата
Duration:i|Длительность приветствия
Message:t|Текст приветствия
#Мир и время
DayCycleSpeedScale:f|Скорость полного цикла суток
DayTimeSpeedScale:f|Скорость дня
DisableWeatherFog:b|Отключить погодный туман
NightTimeSpeedScale:f|Скорость ночи
#Строительство
AllowCaveBuildingPvE:b|Строительство в пещерах PvE
AllowCaveBuildingPvP:b|Строительство в пещерах PvP
AllowCrateSpawnsOnTopOfStructures:b|Появление контейнеров на постройках
AllowIntegratedSPlusStructures:b|Встроенные постройки S+
AlwaysAllowStructurePickup:b|Разрешить подбор построек
AutoDestroyOldStructuresMultiplier:f|Множитель удаления старых построек
DestroyUnconnectedWaterPipes:b|Удалять неподключённые трубы
DisableStructureDecayPvE:b|Отключить разрушение со временем в PvE
EnableExtraStructurePreventionVolumes:b|Дополнительные зоны запрета строительства
FastDecayUnsnappedCoreStructures:b|Ускоренный распад отдельно стоящих опор
ForceAllStructureLocking:b|Блокировка всех построек
IgnoreLimitMaxStructuresInRangeTypeFlag:b|Игнорировать флаг типа лимита построек
MaxGateFrameOnSaddles:i|Лимит ворот на седле
MaxPlatformSaddleStructureLimit:i|Лимит построек на платформенном седле
OnlyAutoDestroyCoreStructures:b|Автоматически удалять только основные опоры
OnlyDecayUnsnappedCoreStructures:b|Износ только неприсоединённых опор
OverrideStructurePlatformPrevention:b|Переопределить ограничения платформ
PerPlatformMaxStructuresMultiplier:f|Лимит построек на одной платформе
PlatformSaddleBuildAreaBoundsMultiplier:f|Размер зоны строительства на седле
PvEAllowStructuresAtSupplyDrops:b|Строительство рядом с грузами в PvE
PvEStructureDecayPeriodMultiplier:f|Период износа построек PvE
PvPStructureDecay:b|Износ построек в PvP
RandomSupplyCratePoints:b|Случайные точки контейнеров
StructureDamageMultiplier:f|Урон от построек
StructurePickupHoldDuration:f|Длительность удержания для подбора
StructurePickupTimeAfterPlacement:f|Время на подбор после размещения
StructurePreventResourceRadiusMultiplier:f|Радиус блокировки ресурсов постройкой
StructureResistanceMultiplier:f|Сопротивление построек
TheMaxStructuresInRange:i|Лимит построек поблизости
MaxStructuresInSmallRadius:i|Лимит построек в малом радиусе
MaxStructuresToProcess:i|Лимит обрабатываемых построек
RadiusStructuresInSmallRadius:f|Малый радиус учёта построек
#Игроки
NonPermanentDiseases:b|Непостоянные болезни
OxygenSwimSpeedStatMultiplier:f|Влияние кислорода на скорость плавания
PlayerCharacterFoodDrainMultiplier:f|Расход пищи игрока
PlayerCharacterHealthRecoveryMultiplier:f|Восстановление здоровья игрока
PlayerCharacterStaminaDrainMultiplier:f|Расход выносливости игрока
PlayerCharacterWaterDrainMultiplier:f|Расход воды игрока
PlayerDamageMultiplier:f|Урон игрока
PlayerResistanceMultiplier:f|Сопротивление игрока
PreventDiseases:b|Отключить болезни
ShowMapPlayerLocation:b|Отображать игрока на карте
#Существа
AllowAnyoneBabyImprintCuddle:b|Уход за детёнышем любым игроком
AllowFlyerCarryPvE:b|Перенос летающими существами в PvE
AllowFlyingStaminaRecovery:b|Восстановление выносливости в полёте
AllowRaidDinoFeeding:b|Кормление рейдовых существ
AutoDestroyDecayedDinos:b|Автоудаление заброшенных существ
bForceCanRideFliers:b|Разрешить езду на летающих существах
DestroyTamesOverTheSoftTameLimit:b|Удаление приручённых сверх мягкого лимита
DinoCharacterFoodDrainMultiplier:f|Расход пищи существ
DinoCharacterHealthRecoveryMultiplier:f|Восстановление здоровья существ
DinoCharacterStaminaDrainMultiplier:f|Расход выносливости существ
DinoCountMultiplier:f|Количество диких существ
DinoDamageMultiplier:f|Урон существ
DinoResistanceMultiplier:f|Сопротивление существ
DisableDinoDecayPvE:b|Отключить износ приручённых в PvE
DisableImprintDinoBuff:b|Отключить бонус импринтинга
MaxPersonalTamedDinos:i|Личный лимит приручённых
MaxTamedDinos:f|Общий лимит приручённых
MaxTamedDinos_SoftTameLimit:i|Мягкий лимит приручённых
MaxTamedDinos_SoftTameLimit_CountdownForDeletionDuration:i|Таймер удаления сверх лимита
PersonalTamedDinosSaddleStructureCost:i|Стоимость седла в лимите приручённых
PreventMateBoost:b|Отключить бонус пары
PvEDinoDecayPeriodMultiplier:f|Период износа приручённых в PvE
PvPDinoDecay:b|Износ приручённых в PvP
RaidDinoCharacterFoodDrainMultiplier:f|Расход пищи рейдовых существ
TamedDinoDamageMultiplier:f|Урон приручённых
TamedDinoResistanceMultiplier:f|Сопротивление приручённых
TamingSpeedMultiplier:f|Скорость приручения
FreezeReaperPregnancy:b|Приостановить беременность Жнецом
#Ресурсы
ClampItemStats:b|Ограничение характеристик предметов
ClampResourceHarvestDamage:b|Ограничение урона при сборе
HarvestAmountMultiplier:f|Количество добываемых ресурсов
HarvestHealthMultiplier:f|Прочность источников ресурсов
ItemStackSizeMultiplier:f|Размер стопки предметов
ResourcesRespawnPeriodMultiplier:f|Период восстановления ресурсов
UseOptimizedHarvestingHealth:b|Оптимизированная прочность ресурсов
#Криокапсулы
AllowCryoFridgeOnSaddle:b|Криохолодильник на седле
DisableCryopodEnemyCheck:b|Отключить проверку врагов у криокапсулы
DisableCryopodFridgeRequirement:b|Криокапсула без холодильника
CryopodNerfDamageMult:f|Урон при ослаблении после криокапсулы
CryopodNerfDuration:i|Длительность ослабления криокапсулы
CryopodNerfIncomingDamageMultPercent:f|Входящий урон при ослаблении криокапсулы
EnableCryopodNerf:b|Ослабление после криокапсулы
EnableCryoSicknessPVE:b|Криоболезнь в PvE
#Племена
PreventTribeAlliances:b|Запрет альянсов племён
TribeLogDestroyedEnemyStructures:b|Писать уничтоженные вражеские постройки в журнал
TribeNameChangeCooldown:f|Перезарядка смены имени племени
bFilterTribeNames:b|Фильтровать имена племён
PreventOutOfTribePinCodeUse:b|Запрет PIN-кодов вне племени
TribeMergeAllowed:b|Разрешить слияние племён
TribeMergeCooldown:f|Перезарядка слияния племён
#Перенос между картами
MaxTributeCharacters:i|Лимит переносимых персонажей
MaxTributeDinos:i|Лимит переносимых существ
MaxTributeItems:i|Лимит переносимых предметов
CrossARKAllowForeignDinoDownloads:b|Принимать чужих существ при переносе
MinimumDinoReuploadInterval:f|Минимальный интервал повторной загрузки существа
noTributeDownloads:b|Запрет загрузки из хранилища переноса
PreventDownloadDinos:b|Запрет получить существо
PreventDownloadItems:b|Запрет получить предметы
PreventDownloadSurvivors:b|Запрет получить персонажа
PreventUploadDinos:b|Запрет отправить существо
PreventUploadItems:b|Запрет отправить предметы
PreventUploadSurvivors:b|Запрет отправить персонажа
TributeCharacterExpirationSeconds:i|Срок хранения персонажа, с
TributeDinoExpirationSeconds:i|Срок хранения существа, с
TributeItemExpirationSeconds:i|Срок хранения предмета, с
#Ragnarok
AllowMultipleTamedUnicorns:b|Несколько приручённых единорогов
EnableVolcano:b|Активность вулкана
UnicornSpawnInterval:i|Интервал появления единорога
VolcanoIntensity:f|Интенсивность вулкана
VolcanoInterval:i|Интервал активности вулкана
#Устаревшие
AllowDeprecatedStructures:b|Устаревшие постройки
bAllowFlyerCarryPVE:b|Старый ключ переноса летающими
bDisableStructureDecayPvE:b|Старый ключ износа построек
ForceFlyerExplosives:b|Старый ключ взрывчатки на летающих
MaxStructuresInRange:i|Прежний лимит построек рядом
NewMaxStructuresInRange:i|Прежний новый лимит построек
PvEStructureDecayDestructionPeriod:i|Прежний срок исчезновения построек";
 const string GameData=@"#Игроки и опыт
CraftingSkillBonusMultiplier:f|Бонус навыка изготовления
CraftXPMultiplier:f|Опыт за изготовление
GenericXPMultiplier:f|Пассивный опыт
HairGrowthSpeedMultiplier:f|Скорость роста волос
HarvestXPMultiplier:f|Опыт за сбор
KillXPMultiplier:f|Опыт за убийства
LimitNonPlayerDroppedItemsCount:i|Лимит выпавших предметов
LimitNonPlayerDroppedItemsRange:i|Радиус лимита выпавших предметов
MaxFallSpeedMultiplier:f|Порог скорости для урона от падения
OverrideMaxExperiencePointsPlayer:i|Предел опыта персонажа
PlayerHarvestingDamageMultiplier:f|Эффективность сбора игроком
PoopIntervalMultiplier:f|Интервал испражнений
UseCorpseLifeSpanMultiplier:f|Время существования трупа
#Правила мира
AutoPvEStartTimeSeconds:f|Начало периода PvE, с
AutoPvEStopTimeSeconds:f|Конец периода PvE, с
bAllowCustomRecipes:b|Пользовательские рецепты
bAllowPlatformSaddleMultiFloors:b|Несколько этажей на седле
bAllowUnlimitedRespecs:b|Сброс навыков без ограничения
BaseTemperatureMultiplier:f|Базовая температура
bAutoPvETimer:b|Расписание PvE
bAutoPvEUseSystemTime:b|Системное время для расписания PvE
bDisableFriendlyFire:b|Отключить урон своим
bDisableLootCrates:b|Отключить контейнеры с добычей
bDisableStructurePlacementCollision:b|Не проверять коллизии при постройке
bIgnoreStructuresPreventionVolumes:b|Игнорировать зоны запрета строительства
bIncreasePvPRespawnInterval:b|Увеличивать задержку возрождения PvP
bPvEDisableFriendlyFire:b|Отключить урон своим в PvE
bShowCreativeMode:b|Разрешить отображение творческого режима
bUseCorpseLocator:b|Маяк у тела игрока
bUseSingleplayerSettings:b|Баланс одиночной игры
bUseTameLimitForStructuresOnly:b|Лимит приручения только для платформ с постройками
CustomRecipeEffectivenessMultiplier:f|Эффективность пользовательских рецептов
CustomRecipeSkillMultiplier:f|Влияние навыка на собственные рецепты
DestroyTamesOverLevelClamp:i|Уровень удаления приручённых при старте
ExcludeItemIndices:i|Индекс исключённого предмета
FastDecayInterval:i|Время ускоренного распада
FishingLootQualityMultiplier:f|Качество рыболовной добычи
FuelConsumptionIntervalMultiplier:f|Интервал потребления топлива
GlobalCorpseDecompositionTimeMultiplier:f|Время разложения тел
GlobalItemDecompositionTimeMultiplier:f|Время исчезновения брошенных предметов
GlobalPoweredBatteryDurabilityDecreasePerSecond:f|Расход заряда батареи в секунду
GlobalSpoilingTimeMultiplier:f|Время порчи продуктов
IncreasePvPRespawnIntervalBaseAmount:f|Базовая задержка возрождения PvP
IncreasePvPRespawnIntervalCheckPeriod:f|Окно учёта повторной смерти PvP
IncreasePvPRespawnIntervalMultiplier:f|Множитель задержки возрождения PvP
PreventBreedingForClassNames:t|Класс с запретом разведения
PreventOfflinePvPConnectionInvincibleInterval:f|Время защиты при подключении
PreventTransferForClassNames:t|Класс с запретом переноса
PvPZoneStructureDamageMultiplier:f|Урон постройкам в специальных зонах PvP
SpecialXPMultiplier:f|Бонус особого опыта
StructureDamageRepairCooldown:i|Задержка ремонта после урона
SupplyCrateLootQualityMultiplier:f|Качество добычи из грузов
AdjustableMutagenSpawnDelayMultiplier:f|Интервал появления мутагена
BaseHexagonRewardMultiplier:f|Награда в гексагонах
bDisableHexagonStore:b|Отключить магазин гексагонов
bDisableDefaultMapItemSets:b|Отключить стартовый набор карты
bDisableGenesisMissions:b|Отключить задания Genesis
bDisableWorldBuffs:b|Отключить эффекты мира
bEnableWorldBuffScaling:b|Масштабировать эффекты мира
bGenesisUseStructuresPreventionVolumes:b|Зоны запрета строительства Genesis
HexagonCostMultiplier:f|Стоимость в гексагонах
WorldBuffScalingEfficacy:f|Эффективность масштабирования эффектов мира
#Растения
CropDecaySpeedMultiplier:f|Скорость увядания культур
CropGrowthSpeedMultiplier:f|Скорость роста культур
#Детёныши
BabyCuddleGracePeriodMultiplier:f|Льготный период ухода
BabyCuddleIntervalMultiplier:f|Интервал ухода за детёнышем
BabyCuddleLoseImprintQualitySpeedMultiplier:f|Скорость утраты импринтинга
BabyFoodConsumptionSpeedMultiplier:f|Расход пищи детёнышами
BabyImprintAmountMultiplier:f|Объём импринтинга за уход
BabyImprintingStatScaleMultiplier:f|Бонус характеристик от импринтинга
BabyMatureSpeedMultiplier:f|Скорость взросления
#Существа и разведение
bAllowUnclaimDinos:b|Разрешить отказ от приручённого
bAllowFlyerSpeedLeveling:b|Прокачка скорости летающих
bAllowSpeedLeveling:b|Прокачка скорости
bDisableDinoBreeding:b|Отключить разведение
bDisableDinoRiding:b|Отключить езду верхом
bDisableDinoTaming:b|Отключить приручение
bFlyerPlatformAllowUnalignedDinoBasing:b|Существа на летающей платформе другого племени
bPassiveDefensesDamageRiderlessDinos:b|Пассивная защита атакует существ без всадника
bUseDinoLevelUpAnimations:b|Анимации повышения уровня
DinoHarvestingDamageMultiplier:f|Эффективность сбора существами
EggHatchSpeedMultiplier:f|Скорость вылупления
LayEggIntervalMultiplier:f|Интервал откладывания яиц
MatingIntervalMultiplier:f|Интервал спаривания
MatingSpeedMultiplier:f|Скорость спаривания
OverrideMaxExperiencePointsDino:i|Предел опыта существа
PassiveTameIntervalMultiplier:f|Интервал пассивного приручения
PreventDinoTameClassNames:t|Класс с запретом приручения
TamedDinoCharacterFoodDrainMultiplier:f|Расход пищи приручёнными
TamedDinoTorporDrainMultiplier:f|Снижение оглушения приручённых
WildDinoCharacterFoodDrainMultiplier:f|Расход пищи дикими
WildDinoTorporDrainMultiplier:f|Снижение оглушения диких
#Правила племён
bPvEAllowTribeWar:b|Войны племён в PvE
bPvEAllowTribeWarCancel:b|Отмена войны племён в PvE
MaxAlliancesPerTribe:i|Предел альянсов племени
MaxNumberOfPlayersInTribe:i|Игроков в племени
MaxTribeLogs:i|Число записей журнала племени
MaxTribesPerAlliance:i|Племён в альянсе
TribeSlotReuseCooldown:f|Задержка повторного использования слота
#Энграммы
bAutoUnlockAllEngrams:b|Автоматически открывать энграммы
bOnlyAllowSpecifiedEngrams:b|Только указанные энграммы
bHexStoreAllowOnlyEngramTradeOption:b|Только обмен энграмм в магазине
#Восстановление ресурсов
ResourceNoReplenishRadiusPlayers:f|Радиус от игрока без восстановления
ResourceNoReplenishRadiusStructures:f|Радиус от построек без восстановления
#Турели
DinoTurretDamageMultiplier:f|Урон турелей-существ
bHardLimitTurretsInRange:b|Жёсткий лимит турелей в радиусе
bLimitTurretsInRange:b|Включить ограничение турелей
LimitTurretsNum:i|Количество турелей в радиусе
LimitTurretsRange:f|Радиус лимита турелей";
}
}