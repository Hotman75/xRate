# Tâches — xRate

## Fait (2026-11-29, non commité)
- [x] Sécurité : capacité `systemAIModels` retirée, codes devise validés, taux invalides ignorés, écriture atomique des fichiers partagés
- [x] Bugs : course sur le cache, cache relu entre app et extension, UTC, `10/0` invalide, petits taux affichés
- [x] Bug préexistant : réglages non enregistrés en Release trimée (JSON par génération de source)
- [x] Bug préexistant : boucle de requêtes quand le montant est vide et la paire absente du cache
- [x] Passage à .NET 10, nettoyage packages et code mort
- [x] Projet de tests xUnit (147 tests) + CI GitHub Actions
- [x] Design Fluent : Mica, thème clair/sombre, pinceaux de thème, police Ubuntu partout, accessibilité (noms, AutomationId, LiveSetting)
- [x] Dernière synchro : app (texte, badge Offline / Update failed, ↻, F5/Ctrl+R) et Command Palette (sous-titre, tags, « Refresh rates »)

## À faire
- [ ] Tester l'extension dans la Command Palette
- [ ] Commit + push, vérifier la CI
- [ ] Vérifier une build Release publiée (Set as default)
- [ ] Nombres au format de l'utilisateur (parseur culture-aware d'abord)
- [ ] Sélecteur de devise avec recherche (DropDownButton)
- [ ] Historique des taux 30 jours (mini-courbe)
- [ ] Devises favorites / récentes
- [ ] Traduction française
