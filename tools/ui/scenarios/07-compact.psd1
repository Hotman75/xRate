# 07-compact : mode compact (largeur 300, une ligne par devise : R5 ; la ligne cible garde CompactCopyButton et
# TargetAmountText), saisie proportionnelle, copie + presse-papiers, epingle, retour a la fenetre
# principale (Expand), re-compact puis fermeture. Ctrl+Alt+X : IGNORE en demo (raccourci global jamais enregistre,
# motif donne par le verbe hotkey).
# Langue en-US ; aucun libelle formate n'est compare en dur : montants lus comme des nombres, nom du bouton
# d'epingle compare avant/apres (il doit changer).
@{
  Id       = '07-compact'
  Title    = 'Compact : saisie, copie, epingle, agrandir, fermer'
  Args     = @('--lang=en-US', '--theme=light', '--amount=100', '--favorites=USD,GBP,JPY', '--selected=USD')
  Requires = @('Interactive', 'Clipboard')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'CompactModeButton'; Timeout = 10 }
    @{ Do = 'invoke'; Id = 'CompactModeButton' }
    @{ Do = 'assert-exists'; Id = 'CompactAmountBox'; Timeout = 8; Note = 'fenetre compacte affichee' }
    @{ Do = 'assert-absent'; Id = 'FavoritesList'; Note = 'la vue principale n est plus affichee' }
    @{ Do = 'assert-exists'; Id = 'CompactExpandButton' }
    @{ Do = 'assert-exists'; Id = 'CompactCloseButton' }
    @{ Do = 'assert-inside'; Id = 'CompactCopyButton'; Note = 'montant converti dans la fenetre compacte' }
    @{ Do = 'assert-text'; Id = 'CompactAmountBox'; Prop = 'Value'; Regex = '100'; Note = 'montant repris de la vue principale' }
    @{ Do = 'shot'; Name = 'compact' }

    # saisie : montants proportionnels
    @{ Do = 'assert-text'; Id = 'TargetAmountText'; Regex = '\d'; Save = 'target100' }
    @{ Do = 'value'; Id = 'CompactAmountBox'; Value = '200' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'TargetAmountText' }; Den = '{target100}'; Expected = 2; Tolerance = 0.002; Timeout = 8; Note = 'montant 200 : converti = 2 x celui de 100' }
    @{ Do = 'value'; Id = 'CompactAmountBox'; Value = '50*2' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'TargetAmountText' }; Den = '{target100}'; Expected = 1; Tolerance = 0.002; Timeout = 8; Note = 'expression 50*2 : converti = celui de 100' }

    # copie : le presse-papiers recoit le montant converti affiche
    @{ Do = 'invoke'; Id = 'CompactCopyButton' }
    @{ Do = 'assert-ratio'; Num = @{ Clipboard = $true }; Den = @{ Id = 'TargetAmountText' }; Expected = 1; Tolerance = 0.002; Timeout = 5; Note = 'presse-papiers = montant converti' }

    # epingle : l'etat bascule (le nom du bouton change), puis revient
    @{ Do = 'assert-text'; Id = 'CompactPinButton'; Regex = '\w'; Save = 'pin0' }
    @{ Do = 'invoke'; Id = 'CompactPinButton' }
    @{ Do = 'assert-text'; Id = 'CompactPinButton'; NotEquals = '{pin0}'; Timeout = 5; Note = 'epingle basculee : libelle different' }
    @{ Do = 'invoke'; Id = 'CompactPinButton' }
    @{ Do = 'assert-text'; Id = 'CompactPinButton'; Equals = '{pin0}'; Timeout = 5; Note = 'epingle remise : libelle initial' }

    # raccourci global : jamais enregistre en demo
    @{ Do = 'hotkey'; Combo = 'Ctrl+Alt+X' }

    # agrandir : retour a la vue principale, montant conserve
    @{ Do = 'invoke'; Id = 'CompactExpandButton' }
    @{ Do = 'assert-exists'; Id = 'FavoritesList'; Timeout = 8; Note = 'vue principale de retour' }
    @{ Do = 'assert-absent'; Id = 'CompactAmountBox'; Timeout = 5; Note = 'fenetre compacte fermee' }
    @{ Do = 'assert-text'; Id = 'FromAmountTextBox'; Prop = 'Value'; Equals = '50*2'; Note = 'saisie conservee a l agrandissement (expression 50*2)' }
    @{ Do = 'shot'; Name = 'retour-principale' }

    # re-compact puis fermeture
    @{ Do = 'invoke'; Id = 'CompactModeButton' }
    @{ Do = 'assert-exists'; Id = 'CompactCloseButton'; Timeout = 8 }
    @{ Do = 'invoke'; Id = 'CompactCloseButton' }
    @{ Do = 'assert-absent'; Id = 'CompactAmountBox'; Timeout = 8; Note = 'fenetre compacte fermee' }
  )
}
