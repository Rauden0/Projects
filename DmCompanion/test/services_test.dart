import 'package:fake_cloud_firestore/fake_cloud_firestore.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:tes/models/battle.dart';
import 'package:tes/models/battle_player.dart';
import 'package:tes/models/campaign.dart';
import 'package:tes/models/campaign_player.dart';
import 'package:tes/models/character.dart';
import 'package:tes/models/enemy.dart';
import 'package:tes/models/enemy_battle.dart';
import 'package:tes/models/event.dart';
import 'package:tes/models/player.dart';
import 'package:tes/services/action_service.dart';
import 'package:tes/services/base_service.dart';
import 'package:tes/services/battle_player_service.dart';
import 'package:tes/services/battle_service.dart';
import 'package:tes/services/campaign_player_service.dart';
import 'package:tes/services/campaign_service.dart';
import 'package:tes/services/character_service.dart';
import 'package:tes/services/enemy_battle_service.dart';
import 'package:tes/services/enemy_service.dart';
import 'package:tes/services/event_service.dart';
import 'package:tes/services/ioc_container.dart';
import 'package:tes/services/player_service.dart';
import 'package:tes/services/turn_action_service.dart';
import 'package:tes/services/turn_service.dart';
import 'package:tes/widgets/character/health_bar.dart';

void main() {
  late FakeFirebaseFirestore firestore;
  final campaignPlayers = CampaignPlayerService();
  final battlePlayers = BattlePlayerService();
  final enemyBattles = EnemyBattleService();
  final enemies = EnemyService(enemyBattles);
  final players = PlayerService(campaignPlayers, battlePlayers);
  final turns = TurnService(TurnActionService(), ActionService());
  final battles = BattleService(battlePlayers, enemyBattles, turns);
  final events = EventService(battles);
  final campaigns = CampaignService(campaignPlayers, battles, events);
  final characters =
      CharacterService(players, enemies, turns, battlePlayers, enemyBattles);

  setUp(() {
    firestore = FakeFirebaseFirestore();
    BaseService.firestore = () => firestore;
    BaseService.currentUserId = () => 'user';
  });

  Future<Player> addPlayer({int health = 50}) async {
    final ref = await players.add(Player(
        id: '', name: 'Ann', health: health, maxHealth: 100, imagePath: ''));
    return (await players.streamById(ref.id).first)!;
  }

  Future<Enemy> addEnemy({int health = 5}) async {
    final ref = await enemies.add(Enemy(
        id: '', name: 'Orc', health: health, maxHealth: 10, imagePath: ''));
    return (await enemies.streamById(ref.id).first)!;
  }

  Future<Player> read(Player player) async =>
      (await players.streamById(player.id).first)!;

  Future<Enemy> readEnemy(Enemy enemy) async =>
      (await enemies.streamById(enemy.id).first)!;

  test('attacking another character changes both', () async {
    final player = await addPlayer();
    final enemy = await addEnemy();
    await characters.attack(
        attacker: player, target: enemy, damage: 3, battleId: 'b', turn: 0);
    expect((await read(player)).totalDamageDealt, 3);
    expect((await read(player)).health, 50);
    expect((await readEnemy(enemy)).health, 2);
  });

  test('attacking oneself keeps all the numbers', () async {
    final player = await addPlayer();
    await characters.attack(
        attacker: player, target: player, damage: 10, battleId: 'b', turn: 0);
    final result = await read(player);
    expect(result.health, 40);
    expect(result.totalDamageDealt, 10);
    expect(result.totalDamageTaken, 10);
  });

  test('healing oneself keeps all the numbers', () async {
    final player = await addPlayer();
    await characters.heal(
        healer: player, target: player, health: 10, battleId: 'b', turn: 0);
    final result = await read(player);
    expect(result.health, 60);
    expect(result.totalHealingDone, 10);
    expect(result.totalHealingTaken, 10);
  });

  test('health stays between zero and the maximum', () async {
    final enemy = await addEnemy();
    await characters.changeHealth(character: enemy, delta: -50);
    expect((await readEnemy(enemy)).health, 0);
    await characters.changeHealth(character: enemy, delta: 50);
    expect((await readEnemy(enemy)).health, 10);
  });

  test('turns come in the order in which they were played', () async {
    final player = await addPlayer();
    for (final turn in [2, 0, 1]) {
      await characters.attack(
          attacker: player,
          target: player,
          damage: 1,
          battleId: 'b',
          turn: turn);
    }
    final result = await turns.streamByBattleId('b').first;
    expect(result.map((turn) => turn.turn), [0, 1, 2]);
  });

  test('the turn of a battle is stored', () async {
    final ref = await battles.add(Battle(
        id: '', campaignId: 'c', name: 'B', year: 1, month: 1, day: 1));
    final battle = (await battles.streamById(ref.id).first)!;
    expect(battle.turn, 0);
    await battles.update(battle.copyWith(turn: 4));
    expect((await battles.streamCurrentBattle('c').first)!.turn, 4);
    await battles.update(battle.copyWith(isFinished: true));
    expect(await battles.streamCurrentBattle('c').first, isNull);
  });

  test('deleting a campaign deletes only what belongs to it', () async {
    final player = await addPlayer();
    final ids = <String>[];
    for (final name in ['deleted', 'kept']) {
      final id = (await campaigns.add(Campaign(id: '', name: name))).id;
      ids.add(id);
      await campaignPlayers
          .add(CampaignPlayer(id: '', campaignId: id, playerId: player.id));
      await events.add(Event(
          id: '', campaignId: id, name: 'E', year: 1, month: 1, day: 1));
      final battle = await battles.add(Battle(
          id: '', campaignId: id, name: 'B', year: 1, month: 1, day: 1));
      await battlePlayers.add(BattlePlayer(
          id: '', battleId: battle.id, playerId: player.id, order: 0));
      await enemyBattles.add(
          EnemyBattle(id: '', battleId: battle.id, enemyId: 'e', order: 1));
      await characters.attack(
          attacker: player,
          target: player,
          damage: 1,
          battleId: battle.id,
          turn: 0);
    }

    await campaigns.delete((await campaigns.streamById(ids.first).first)!);

    for (final collection in [
      'campaigns',
      'campaign_players',
      'events',
      'battles',
      'battle_players',
      'enemy_battles',
      'turns',
      'turnActions',
      'actions',
      'players',
    ]) {
      final docs = await firestore.collection('users/user/$collection').get();
      expect(docs.size, 1, reason: collection);
    }
  });

  testWidgets('the health buttons work for an enemy', (tester) async {
    get.registerSingleton<CharacterService>(characters);
    addTearDown(get.reset);
    final enemy = (await tester.runAsync(addEnemy))!;

    await tester.pumpWidget(MaterialApp(
      home: Scaffold(body: Center(child: HealthBar(player: enemy))),
    ));
    await tester.tap(find.byType(IconButton).last);
    await tester.pumpAndSettle();
    await tester.enterText(find.byType(TextField), '2');
    await tester.testTextInput.receiveAction(TextInputAction.done);
    await tester.pumpAndSettle();

    final Character result = (await tester.runAsync(() => readEnemy(enemy)))!;
    expect(result.health, 3);
  });
}
