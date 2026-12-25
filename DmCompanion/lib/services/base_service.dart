import 'package:cloud_firestore/cloud_firestore.dart';
import 'package:firebase_auth/firebase_auth.dart';
import 'package:flutter/material.dart';
import 'package:tes/models/base_model.dart';

class BaseService<T extends BaseModel> {
  final String collectionPath;
  final T Function(Map<String, dynamic> json) fromJson;
  BaseService({required this.collectionPath, required this.fromJson});

  @visibleForTesting
  static FirebaseFirestore Function() firestore =
      () => FirebaseFirestore.instance;

  @visibleForTesting
  static String? Function() currentUserId =
      () => FirebaseAuth.instance.currentUser?.uid;

  /// The collection of the user who is signed in right now.
  @protected
  CollectionReference<T> get collection {
    final userId = currentUserId();
    if (userId == null) {
      throw StateError('No user is signed in');
    }

    return firestore()
        .collection('users/$userId/$collectionPath')
        .withConverter(
      fromFirestore: (snapshot, options) {
        final json = snapshot.data() ?? {};
        json['id'] = snapshot.id;
        return fromJson(json);
      },
      toFirestore: (entity, options) {
        final json = entity.toJson();
        json.remove('id');
        return json;
      },
    );
  }

  Stream<List<T>> get stream {
    return collection.snapshots().map((snapshot) {
      return snapshot.docs.map((doc) => doc.data()).toList();
    });
  }

  Stream<T?> streamById(String id) {
    return collection.doc(id).snapshots().map((snapshot) => snapshot.data());
  }

  Future<List<T>> getWhere(String field, String value) async {
    final snapshot = await collection.where(field, isEqualTo: value).get();
    return snapshot.docs.map((doc) => doc.data()).toList();
  }

  Future<void> deleteWhere(String field, String value) async {
    final snapshot = await collection.where(field, isEqualTo: value).get();
    await Future.wait(snapshot.docs.map((doc) => doc.reference.delete()));
  }

  Future<DocumentReference<T>> add(T entity) {
    return collection.add(entity);
  }

  Future<void> delete(T entity) {
    return deleteById(entity.id);
  }

  Future<void> deleteById(String id) {
    return collection.doc(id).delete();
  }

  Future<void> update(T entity) {
    return collection.doc(entity.id).set(entity);
  }
}
