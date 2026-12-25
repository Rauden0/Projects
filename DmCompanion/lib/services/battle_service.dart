import 'package:tes/models/battle.dart';
import 'package:tes/services/base_service.dart';
import 'package:tes/services/battle_player_service.dart';
import 'package:tes/services/enemy_battle_service.dart';
import 'package:tes/services/turn_service.dart';

const _collectionPath = 'battles';

class BattleService extends BaseService<Battle> {
  final BattlePlayerService _battlePlayerService;
  final EnemyBattleService _enemyBattleService;
  final TurnService _turnService;

  BattleService(
      this._battlePlayerService, this._enemyBattleService, this._turnService)
      : super(
          collectionPath: _collectionPath,
          fromJson: (json) => Battle.fromJson(json),
        );

  Future<Battle?> currentBattle(String campaignId) async {
    return await collection
        .where('campaignId', isEqualTo: campaignId)
        .where('isFinished', isEqualTo: false)
        .get()
        .then((snapshot) => snapshot.docs.map((doc) => doc.data()).firstOrNull);
  }

  Stream<Battle?> streamCurrentBattle(String campaignId) {
    return streamByCampaignId(campaignId).map(
        (battles) => battles.where((battle) => !battle.isFinished).firstOrNull);
  }

  Stream<List<Battle>> streamByCampaignId(String campaignId) {
    return collection
        .where('campaignId', isEqualTo: campaignId)
        .snapshots()
        .map((snapshot) => snapshot.docs.map((doc) => doc.data()).toList());
  }

  Future<void> deleteByCampaignId(String campaignId) async {
    for (final battle in await getWhere('campaignId', campaignId)) {
      await delete(battle);
    }
  }

  @override
  Future<void> delete(Battle entity) async {
    await _turnService.deleteByBattleId(entity.id);
    await _battlePlayerService.deleteWhere('battleId', entity.id);
    await _enemyBattleService.deleteWhere('battleId', entity.id);
    await super.delete(entity);
  }
}
